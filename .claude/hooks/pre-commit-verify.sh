#!/usr/bin/env bash
#
# PreToolUse hook: verify the tree before any `git commit` reaches the shell.
#
# Three checks, deliberately asymmetric:
#   1. Clean Release build  -> BLOCKS the commit (exit 2). `--no-incremental` is the
#      whole point: an incremental build can hide a warning that a full build reports,
#      which is how a "build is clean" claim has been wrong before.
#   2. `PublicAPI.Unshipped.txt` diff -> WARNS only. The PublicApiAnalyzers package is
#      enabled repo-wide, so an *undeclared* API change is already a build error and is
#      caught by check 1. The gap it cannot see is a change that was declared in
#      Unshipped.txt — that turns the build green while the break is still real.
#   3. `check-docs-i18n.sh` output -> WARNS only. A source edit and its translation may
#      legitimately land in separate commits, so blocking here would be wrong; the Docs
#      Check workflow is the gate. The value is hearing about it before a push turns CI
#      red, rather than after.
#
# WARNING: this hook must fail open. Anything it cannot parse, locate, or run exits 0
# and lets the commit through. A verification hook that wedges the repo is worse than
# one that occasionally misses.
#
# NOTE: `.claude/settings.json` runs this file from $CLAUDE_PROJECT_DIR, the main checkout, even
# in a worktree session. A change to it or to commit-targets.py takes effect for every session
# only once the main checkout is updated, not when it is committed on a worktree branch.
#
set -uo pipefail

SOLUTION="Polhem.slnx"

payload=$(cat 2>/dev/null) || exit 0

# Cheap pre-filter on the raw text, so the common non-commit command costs no interpreter start.
printf '%s' "$payload" | grep -q 'commit' || exit 0

# Claude Code starts this hook in the project directory, and for a session working in a worktree
# under .claude/worktrees/ that is still the main checkout. Neither the hook's cwd nor
# $CLAUDE_PROJECT_DIR says which tree the commit is in; the payload's `cwd` field does.
# commit-targets.py starts from it and walks the command as a shell would (`cd`, `pushd`,
# `git -C`, newlines, heredoc commit messages), printing the directory of each `git commit`.
# It needs python3; without it the hook lets the commit through.
command -v python3 >/dev/null 2>&1 || exit 0
targets=$(printf '%s' "$payload" | python3 "$(dirname "$0")/commit-targets.py" 2>/dev/null) || exit 0
[[ -n "$targets" ]] || exit 0

# Each distinct repository root that holds this solution. A commit in some other repository
# (the plugin repo, a sample clone) has no solution there, and this hook has no say over it.
roots=()
while IFS= read -r target; do
    root=$(git -C "$target" rev-parse --show-toplevel 2>/dev/null) || continue
    [[ -f "$root/$SOLUTION" ]] || continue
    for known in "${roots[@]+"${roots[@]}"}"; do
        [[ "$known" == "$root" ]] && continue 2
    done
    roots+=("$root")
done <<<"$targets"
(( ${#roots[@]} > 0 )) || exit 0

command -v dotnet >/dev/null 2>&1 || exit 0

build_log=$(mktemp -t polhem-precommit-build) || exit 0
trap 'rm -f "$build_log"' EXIT

notice=""

for repo_root in "${roots[@]}"; do
    cd "$repo_root" 2>/dev/null || continue

    # ---------------------------------------------------------------------------
    # Check 1 — full, non-incremental Release build. Blocking.
    # ---------------------------------------------------------------------------
    if ! dotnet build "$SOLUTION" --configuration Release --no-incremental -v q -nologo \
            >"$build_log" 2>&1; then
        {
            echo "COMMIT BLOCKED: the clean Release build of $repo_root failed."
            echo
            grep -Ei "error|warning" "$build_log" | head -30
            echo
            echo "Note: this repository sets TreatWarningsAsErrors=true, so a warning is a failure."
            echo "This was a full --no-incremental build; existing obj/ output did not affect it."
            echo "Fix the build, then commit again."
        } >&2
        exit 2
    fi

    # ---------------------------------------------------------------------------
    # Check 2 — public API surface changes. Advisory only.
    # ---------------------------------------------------------------------------
    api_files=$(git diff HEAD --name-only -- '*PublicAPI.Unshipped.txt' 2>/dev/null)
    if [[ -n "$api_files" ]]; then
        api_diff=$(git diff HEAD -- '*PublicAPI.Unshipped.txt' 2>/dev/null \
                   | grep -E '^[+-][^+-]' | head -40)

        api_notice=$(printf '%s\n' \
            "PublicAPI.Unshipped.txt changed (not blocked; the compatibility needs an explicit judgement):" \
            "" \
            "$api_diff" \
            "" \
            "The analyzer only guarantees that a change is declared, not that it is compatible. Adding an" \
            "optional parameter to an existing public member, or changing a signature or a type, is still" \
            "binary-incompatible even when the declaration turns the build green." \
            "State the compatibility judgement in the commit message or in your reply.")
        notice="${notice:+$notice$'\n\n'}$api_notice"
    fi

    # ---------------------------------------------------------------------------
    # Check 3 — translation sync of docs/<lang>/. Advisory only.
    # ---------------------------------------------------------------------------
    if [[ -x ./check-docs-i18n.sh ]]; then
        i18n_out=$(./check-docs-i18n.sh 2>&1 | head -30)
        if [[ -n "$i18n_out" ]]; then
            i18n_notice=$(printf '%s\n' \
                "The translation sync check reported something (not blocked; after a push, the Docs Check" \
                "workflow fails on the items marked as errors):" \
                "" \
                "$i18n_out" \
                "" \
                "A source and its translation may be committed separately but must be pushed together." \
                "Each message says how to fix it.")
            notice="${notice:+$notice$'\n\n'}$i18n_notice"
        fi
    fi

done

[[ -n "$notice" ]] || exit 0

printf '%s\n' "$notice" >&2

# stderr is not reliably surfaced on a non-blocking exit, so also emit the notice as a
# systemMessage. python3 builds the JSON to keep the embedded diff correctly escaped;
# if it is unavailable the stderr copy above still stands.
if command -v python3 >/dev/null 2>&1; then
    NOTICE="$notice" python3 -c \
        'import json, os; print(json.dumps({"systemMessage": os.environ["NOTICE"]}))' \
        2>/dev/null || true
fi

exit 0
