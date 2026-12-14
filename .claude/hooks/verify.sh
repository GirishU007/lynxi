#!/usr/bin/env bash
# Stop hook: runs the project's verification command when Claude finishes a turn.
# EDIT THE COMMAND BELOW for your stack. Keep it fast (< 60 s) or Claude will dread it.
# Examples:  npm test --silent | dotnet test --nologo | pytest -q | go test ./...
# Needs Docker running: the database tests start a real PostgreSQL.
VERIFY_CMD="${VERIFY_CMD:-dotnet test src/api --nologo && npm --prefix src/web run check --silent && npm --prefix src/mobile run check --silent}"
cd "$(git rev-parse --show-toplevel 2>/dev/null || pwd)" || exit 0
out=$(bash -c "$VERIFY_CMD" 2>&1)
status=$?
[ "$status" -eq 0 ] && exit 0
if [ "$status" -eq 126 ] || [ "$status" -eq 127 ]; then
  # The command itself could not run (not installed, not executable). Blocking on that would
  # never resolve, so warn without blocking: any exit code other than 0 or 2 is non-blocking.
  {
    printf 'verify.sh: VERIFY_CMD could not run (exit %s): %s\n' "$status" "$VERIFY_CMD"
    printf '%s\n' "$out" | tail -n 5
  } >&2
  exit 1
fi
# Exit 2 blocks the stop. Claude Code passes stderr back to Claude as the reason,
# so the failure output goes there as plain text (no JSON, nothing to escape).
{
  printf 'Verification failed (exit %s): %s\n' "$status" "$VERIFY_CMD"
  printf '%s\n' "$out" | tail -n 40
} >&2
exit 2
