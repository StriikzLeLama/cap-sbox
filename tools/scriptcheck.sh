#!/bin/sh
# s&box runs .csx scripts through its own script compiler, which accepts only a C# subset (see
# docs/CONVENTIONS.md). Roslyn (tools/typecheck) does NOT catch those errors; the open editor logs them
# when it recompiles a saved .csx. Usage:
#   n=$(tools/scriptcheck.sh mark)    # before saving files
#   tools/scriptcheck.sh "$n"         # a few seconds after: the script errors logged since
LOG="${SBOX_LOG:-G:/SteamLibrary/steamapps/common/sbox/logs/sbox-dev.log}"
if [ "$1" = mark ]; then wc -l < "$LOG"; exit 0; fi
tail -n "+$(( ${1:-0} + 1 ))" "$LOG" | grep -E '\.csx\([0-9]+,[0-9]+\)|\[Generic\] : ' | sed -E 's/^.*\[Generic\] [^:]+: //' | sort -u
