#!/usr/bin/env bash
# Prints the CHANGELOG.md section of a version, its headings raised one level, to start the release notes with.
# Usage: changelog-section.sh <X.Y.Z|Unreleased> [CHANGELOG.md]
# Fails when the section is missing or empty.
set -euo pipefail

version="$1"
changelog="${2:-CHANGELOG.md}"

section=$(awk -v heading="## [$version]" '
  /^## / { if (found) exit; if (index($0, heading) == 1) { found = 1; next } }
  /^\[[^]]+\]: / { if (found) exit }
  found { print }
' "$changelog" | sed -e 's/^###/##/' -e '/./,$!d')

if [[ -z "${section//[[:space:]]/}" ]]; then
  echo "::error file=$changelog::$changelog has no '## [$version]' section, or it is empty." >&2
  exit 1
fi

printf '%s\n' "$section"
