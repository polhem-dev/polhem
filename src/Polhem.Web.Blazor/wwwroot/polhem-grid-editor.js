// Keys pressed before a cell's editor arrives are queued and replayed in order, because opening an editor takes a round
// trip on Blazor Server. Those keys would otherwise be lost, and a Tab would leave a cell whose editor is still on its way.
const TEXT_CELL = 'polhem-grid-cell__text';
// An editor that has not arrived by then never will (the form left edit mode, or the circuit is gone), so keys go back to
// the browser rather than wait for it.
const OPENING_TIMEOUT_MS = 10000;
const FOCUSABLE = 'a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled), [tabindex]:not(:disabled), [contenteditable]';
let queue = [];
let openingSince = 0;
// The cell Escape returned the focus to: it rests until a key opens it.
let restingCell = null;
// What holds the cell being opened. The render that brings the editor removes the text, so until script focuses the
// editor the focus is on the body, and only this still tells a click on that cell from a click elsewhere.
let openingSlot = null;

function isOpening() {
    if (openingSince === 0) return false;
    if (Date.now() - openingSince < OPENING_TIMEOUT_MS) return true;
    openingSince = 0;
    queue = [];
    return false;
}

function isTextCell(element) {
    return !!element && !!element.classList && element.classList.contains(TEXT_CELL);
}

// The focus opens a cell, except the one a closed editor just returned it to. The second focus event opens that one.
function openRestingCell(text) {
    openingSince = Date.now();
    openingSlot = text.parentElement;
    text.dispatchEvent(new FocusEvent('focus'));
}

document.addEventListener('focusin', event => {
    if (!isTextCell(event.target)) return;
    if (event.target === restingCell) {
        restingCell = null;
    } else {
        openingSince = Date.now();
        openingSlot = event.target.parentElement;
    }
}, true);

document.addEventListener('keydown', event => {
    const active = document.activeElement;
    const isResting = isTextCell(active) && !isOpening();
    if (!isOpening() && !isResting) return;
    if (event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey) {
        queue.push({ text: event.key });
        event.preventDefault();
        if (isResting) openRestingCell(active);
    } else if (event.key === 'Tab' && isOpening()) {
        // Leaving now would strand what is queued and race the editor for the focus, so the move waits for the editor.
        queue.push({ tab: true, backwards: event.shiftKey });
        event.preventDefault();
    } else if (event.key === 'Enter' && isOpening()) {
        // Enter commits the editor, which is not there yet, so it waits with the keys typed before it.
        queue.push({ enter: true });
        event.preventDefault();
    } else if (event.key === 'Escape') {
        queue = [];
    }
}, true);

// A click elsewhere while keys are queued would give the next editor to another cell, and the keys would land there. The
// click waits until the keys reached the cell they were typed on, and leaving that cell has written them.
document.addEventListener('mousedown', event => {
    isOpening();
    if (queue.length === 0) return;
    event.preventDefault();
    event.stopPropagation();
    if (event.button !== 0 || isOnOpeningCell(event.target)) return;
    queue = queue.filter(item => !item.click);
    queue.push({ click: true, target: event.target, clickTarget: null });
}, true);

// WARNING: the browser fires `click` even when `mousedown` was stopped. A button such as Save must not run before the
// queued text is written, so it waits as well.
document.addEventListener('click', event => {
    isOpening();
    const pending = queue.find(item => item.click);
    if (!pending) return;
    pending.clickTarget = event.target;
    event.preventDefault();
    event.stopPropagation();
}, true);

// WARNING: the focused element alone is not enough. Between the render and the call that focuses the editor the focus is
// on the body, which contains everything, so a click elsewhere was stopped and never replayed: the editor kept the text
// and the value was not written. `LateFocus_TypeThenClickOutside_WritesTheText` holds that moment open.
function isOnOpeningCell(target) {
    const active = document.activeElement;
    if (active && active !== document.body && active.contains(target)) return true;
    return !!openingSlot && openingSlot.isConnected && openingSlot.contains(target);
}

function followClick(pending) {
    const target = pending.target.closest(FOCUSABLE);
    target?.focus();
    if (!isTextCell(document.activeElement)) {
        // No editor is coming, so keys typed after the click go where it landed.
        const typed = queue.filter(item => item.text).map(item => item.text).join('');
        queue = [];
        if (typed.length > 0) document.execCommand('insertText', false, typed);
    }
    if (pending.clickTarget) {
        pending.clickTarget.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, view: window }));
    }
}

function nextStop(from, backwards) {
    const table = from.closest('table');
    if (!table) return null;
    const stops = [...table.querySelectorAll(`.${TEXT_CELL}, .polhem-grid-cell__editor`)];
    return stops[stops.indexOf(from) + (backwards ? -1 : 1)] ?? null;
}

// The render that brings the text back can arrive after the call that closed the editor returned.
function focusTextWhenRendered(row, attempts, resume) {
    const text = row?.querySelector(`.${TEXT_CELL}`);
    if (text) {
        restingCell = text;
        text.focus();
        if (resume) resumeQueue(text);
    } else if (attempts > 0) {
        requestAnimationFrame(() => focusTextWhenRendered(row, attempts - 1, resume));
    } else if (resume) {
        abandonQueue();
    }
}

// Replays what followed Enter as if it were pressed on the cell now at rest.
//
// WARNING: every path that leaves an editor with keys still queued must end here, in `abandonQueue`, or in a cell that is
// opening. While anything is queued, `mousedown` and `click` are held for an editor to replay, so without one no button on
// the page works again.
function resumeQueue(text) {
    openingSince = 0;
    // Enter does nothing on a cell at rest.
    while (queue[0]?.enter) queue.shift();
    if (queue.length === 0) return;
    if (queue[0].text) {
        openRestingCell(text);
        return;
    }
    const next = queue.shift();
    // A click on something that takes no focus leaves the cell too.
    if (next.click) text.blur();
    followLeave(text, next);
}

// No editor is coming for the queued keys. A click among them still runs, and so do the keys typed after it.
function abandonQueue() {
    openingSince = 0;
    const clickAt = queue.findIndex(item => item.click);
    const pendingClick = queue[clickAt];
    queue = pendingClick ? queue.slice(clickAt + 1) : [];
    if (pendingClick) followClick(pendingClick);
}

function findInput(editor) {
    return editor?.querySelector('input:not([type=checkbox]), textarea, select, input, [role=combobox]') ?? null;
}

// Takes the text typed for the editor that arrived and the key or click that leaves it. What came after that stays queued,
// because it was not meant for this editor. Enter leaves only an editor it commits; in a multi-line one it is a new line.
function takeQueuedForEditor(input, commitsOnEnter) {
    const leaveAt = queue.findIndex(item => item.tab || item.click || (item.enter && commitsOnEnter));
    const end = leaveAt < 0 ? queue.length : leaveAt;
    const newLine = input.tagName === 'TEXTAREA' ? '\n' : '';
    const typed = queue.slice(0, end).map(item => item.text ?? newLine).join('');
    const pendingLeave = queue[end] ?? null;
    queue = queue.slice(end + 1);
    return { typed, pendingLeave };
}

function followLeave(from, pendingLeave) {
    if (pendingLeave.click) {
        followClick(pendingLeave);
        return;
    }
    const stop = nextStop(from, pendingLeave.backwards);
    stop?.focus();
    // Past the last cell, or before the first, no cell takes the keys typed after the Tab.
    if (!isTextCell(stop)) abandonQueue();
}

export function focusEditor(editor, cell, openPopupSelector) {
    // The user clicked on while this editor was on its way, and the cell now focused has its own editor coming.
    if (isTextCell(document.activeElement) && isOpening()) return;
    const input = findInput(editor);
    if (!input) {
        abandonQueue();
        return;
    }
    const original = input.value;
    input.focus();
    input.select?.();

    const close = () => {
        const row = editor.closest('td');
        // Keys and clicks keep queueing behind what is left until the text is back.
        const resume = queue.length > 0;
        if (resume) openingSince = Date.now();
        cell.invokeMethodAsync('CloseEditor').then(() => focusTextWhenRendered(row, 20, resume));
    };
    // Leaving the input fires `change`, which writes the value, and that event reaches the server before the call that
    // closes the editor.
    const commitAndClose = () => {
        input.blur();
        close();
    };
    // Enter commits a typed value only. A multi-line input keeps it for a new line, and a drop-down (a button, or an input
    // it keeps read-only) keeps it for opening its list.
    const commitsOnEnter = input.tagName === 'INPUT' && input.type !== 'checkbox' && !input.readOnly;

    editor.addEventListener('keydown', event => {
        if (document.querySelector(openPopupSelector)) return;
        if (event.key === 'Escape') {
            // Back to the value on focus, so leaving fires no `change`, and whatever was typed is dropped.
            input.value = original;
            event.stopPropagation();
            close();
        } else if (event.key === 'Enter' && commitsOnEnter
            && !event.shiftKey && !event.ctrlKey && !event.metaKey && !event.altKey) {
            event.preventDefault();
            event.stopPropagation();
            commitAndClose();
        }
    }, true);

    openingSince = 0;
    const { typed, pendingLeave } = takeQueuedForEditor(input, commitsOnEnter);
    if (typed.length > 0 && !input.readOnly) {
        // WARNING: never set `value` here. A value set from script does not fire `change` when the input is left, so the
        // text would show and then be lost. Inserted text counts as typing.
        document.execCommand('insertText', false, typed);
    }
    if (pendingLeave?.enter) {
        commitAndClose();
    } else if (pendingLeave) {
        input.blur();
        followLeave(editor, pendingLeave);
    }
}
