#!/usr/bin/env bash
# Exit 2 feeds the reason back to the agent; stdout must stay empty.
INPUT=$(cat)

FILE=$(printf '%s' "$INPUT" | node -e '
let s = "";
process.stdin.on("data", d => s += d).on("end", () => {
  try {
    const j = JSON.parse(s);
    process.stdout.write(
      (j.tool_response && j.tool_response.filePath) ||
      (j.tool_input && j.tool_input.file_path) ||
      ""
    );
  } catch {
    process.stdout.write("");
  }
});
' 2>/dev/null)

[ -z "$FILE" ] && exit 0

NORMALIZED="${FILE//\\//}"
case "$NORMALIZED" in
  */Localization/en-US.json) ;;
  *) exit 0 ;;
esac

[ -f "$FILE" ] || exit 0

if ! node -e 'JSON.parse(require("fs").readFileSync(process.argv[1], "utf8"))' "$FILE" 2>/dev/null; then
  echo "en-US.json is not valid JSON after this edit. Fix the syntax (e.g. trailing comma, unquoted key, mismatched brace) before continuing." >&2
  exit 2
fi

exit 0
