#!/usr/bin/env bash
# PostToolUse hook: auto-format the file Claude just edited, if a formatter is installed.
# Receives the tool event as JSON on stdin; exits 0 always so it never blocks Claude.
f=$(python3 -c 'import sys,json; print(json.load(sys.stdin).get("tool_input",{}).get("file_path",""))' 2>/dev/null || true)
[ -z "$f" ] && exit 0
case "$f" in
  *.js|*.jsx|*.ts|*.tsx|*.json|*.css|*.md) command -v npx >/dev/null && npx --no-install prettier --write "$f" >/dev/null 2>&1 ;;
  *.cs)  command -v dotnet >/dev/null && dotnet format whitespace --include "$f" >/dev/null 2>&1 ;;
  *.py)  command -v black  >/dev/null && black -q "$f" >/dev/null 2>&1 ;;
esac
exit 0
