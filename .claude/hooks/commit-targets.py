#!/usr/bin/env python3
"""Print the directory each `git commit` in a PreToolUse Bash payload runs in, one per line.

Read by `pre-commit-verify.sh`, which builds the repository each printed directory belongs to.
Prints nothing when the command does not commit, and exits non-zero only when the payload itself
cannot be read; the caller treats both as "let the commit through".

Why the payload and not the hook's own directory: Claude Code starts the hook in the project
directory, which is the main checkout even for a session working in a worktree under
`.claude/worktrees/`. The session's own directory is the payload's `cwd` field. From there the
command is walked as a shell would run it, so that `cd`, `pushd` and `git -C` move the target and
text inside a commit message, a heredoc or the tool's description does not.
"""

import json
import os
import re
import shlex
import sys

SEPARATORS = {";", "&&", "||", "|", "&", "(", ")", "|&", ";;"}
HEREDOC = re.compile(r"<<-?\s*(['\"]?)([A-Za-z_][A-Za-z0-9_]*)\1")
ASSIGNMENT = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*=")
# Git options placed before the subcommand that take the next word as their value.
GIT_OPTIONS_WITH_VALUE = {"-c", "--git-dir", "--work-tree", "--namespace", "--exec-path",
                          "--super-prefix", "--config-env", "--list-cmds"}


def strip_heredoc_bodies(command):
    """Drop heredoc bodies, which are data (usually the commit message) and not commands."""
    lines = command.split("\n")
    kept = []
    delimiters = []
    for line in lines:
        if delimiters:
            if line.strip() == delimiters[0]:
                delimiters.pop(0)
            continue
        kept.append(line)
        delimiters.extend(match.group(2) for match in HEREDOC.finditer(line))
    return "\n".join(kept)


def resolve(path, base):
    path = os.path.expanduser(path)
    return os.path.normpath(os.path.join(base, path))


def simple_commands(command):
    command = strip_heredoc_bodies(command.replace("\\\n", " "))
    # A newline ends a command just as `;` does. One inside a quoted message stays in its token.
    lexer = shlex.shlex(command.replace("\n", " ; "), posix=True, punctuation_chars=True)
    lexer.whitespace_split = True
    words = []
    for token in lexer:
        if token in SEPARATORS or set(token) <= set(";&|()"):
            if words:
                yield words
            words = []
        else:
            words.append(token)
    if words:
        yield words


def git_commit_dir(words, current):
    """Return the directory a `git ... commit` runs in, or None when the words are not one."""
    index = 1
    directory = current
    while index < len(words):
        word = words[index]
        if word == "-C" and index + 1 < len(words):
            directory = resolve(words[index + 1], directory)
            index += 2
        elif word in GIT_OPTIONS_WITH_VALUE and index + 1 < len(words):
            index += 2
        elif word.startswith("-"):
            index += 1
        else:
            return directory if word == "commit" else None
    return None


def change_directory(words, current, stack):
    """Return the directory after a `cd`, `pushd` or `popd`, keeping the `pushd` stack; any other command stays put."""
    name = os.path.basename(words[0])
    if name == "popd" and stack:
        return stack.pop()
    if name not in ("cd", "pushd"):
        return current
    candidate = resolve(words[1] if len(words) > 1 else "~", current)
    if not os.path.isdir(candidate):
        return current
    if name == "pushd":
        stack.append(current)
    return candidate


def commit_dirs(command, cwd):
    current = cwd
    stack = []
    targets = []
    for words in simple_commands(command):
        while words and ASSIGNMENT.match(words[0]):
            words = words[1:]
        if not words:
            continue
        if os.path.basename(words[0]) != "git":
            current = change_directory(words, current, stack)
            continue
        directory = git_commit_dir(words, current)
        if directory and directory not in targets:
            targets.append(directory)
    return targets


def main():
    try:
        payload = json.load(sys.stdin)
        command = payload["tool_input"]["command"]
    except (ValueError, KeyError, TypeError):
        return 1
    if not isinstance(command, str):
        return 1
    cwd = payload.get("cwd")
    if not isinstance(cwd, str) or not os.path.isdir(cwd):
        cwd = os.getcwd()

    try:
        targets = commit_dirs(command, cwd)
    except ValueError:
        # Unbalanced quoting defeats the tokenizer. Verify the session's directory rather than
        # skip, when the text still looks like a commit.
        targets = [cwd] if re.search(r"\bgit\b[^\n]*\bcommit\b", command) else []

    for target in targets:
        print(target)
    return 0


if __name__ == "__main__":
    sys.exit(main())
