#!/bin/sh
# s&box runs .csx scripts through its own script compiler, which accepts only a C# subset (see
# docs/CONVENTIONS.md). Roslyn (tools/typecheck) does NOT catch those errors; the open editor logs them
# when it recompiles a saved .csx. Usage:
#   n=$(tools/scriptcheck.sh mark)    # before saving files
#   tools/scriptcheck.sh "$n"         # a few seconds after: the script errors logged since
#   tools/scriptcheck.sh bodies       # compiles every method now (otherwise done at its first call) and lists the refused ones
LOG="${SBOX_LOG:-G:/SteamLibrary/steamapps/common/sbox/logs/sbox-dev.log}"
if [ "$1" = bodies ]; then
	CLI="${SBOX_CLI:-G:/SteamLibrary/steamapps/common/sbox/bin/managed/sbox-cli.exe}"
	PID="${SBOX_PID:-$("$CLI" --list | grep -m1 '"pid"' | tr -dc 0-9)}" # the open editor
	"$CLI" --connect "$PID" --call run_csharp "{\"path\":\"$(cd "$(dirname "$0")" && pwd -W)/compile_bodies.cs\"}"
	# A script refused as a whole keeps running in its last good version: only the log says so
	cd "$(dirname "$0")/../cap_sbox/Assets" && grep -E '\[Generic\] cap/.*\.csx: .*\.csx\([0-9]+,[0-9]+\)' "$LOG" | while read -r day hour rest; do
		file=$(echo "$rest" | sed -E 's/^\[Generic\] ([^:]+): .*/\1/')
		at=$(date -d "$(echo "$day" | tr / -) ${hour%%.*}" +%s 2>/dev/null) || continue
		[ -f "$file" ] && [ "$at" -ge "$(stat -c %Y "$file")" ] && echo "REFUSED $rest"
	done | sort -u
	exit 0
fi
if [ "$1" = mark ]; then wc -l < "$LOG"; exit 0; fi
tail -n "+$(( ${1:-0} + 1 ))" "$LOG" | grep -E '\.csx\([0-9]+,[0-9]+\)|Breen\.ScriptException|\[Generic\] : ' | sed -E 's/^.*\[Generic\] [^:]+: //' | sort -u
