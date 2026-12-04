#!/bin/sh
# usage: studio.sh <tool> '<json args>'
# Set STUDIO_MCP_TOOL to the MCP launcher path to select a specific account.
if [ -z "${1:-}" ]; then
    echo "usage: studio.sh <tool> '<json args>'" >&2
    exit 2
fi
runtime=${STUDIO_MCP_TOOL:-}
if [ -z "$runtime" ] && [ -n "${APPDATA:-}" ]; then
    data_dir=$APPDATA
    if command -v cygpath >/dev/null 2>&1; then
        data_dir=$(cygpath -u "$data_dir") || exit 1
    fi
    for candidate in "$data_dir"/@ai-work-platform/platform-desktop/accounts/*/runtime/mcp-tool.cjs; do
        [ -f "$candidate" ] || continue
        if [ -n "$runtime" ]; then
            echo "Multiple Studio accounts found. Set STUDIO_MCP_TOOL to the intended launcher." >&2
            exit 1
        fi
        runtime=$candidate
    done
fi
if [ -n "$runtime" ] && command -v cygpath >/dev/null 2>&1; then
    runtime=$(cygpath -u "$runtime") || exit 1
fi
if [ ! -f "$runtime" ]; then
    echo "Studio launcher not found. Set STUDIO_MCP_TOOL to its mcp-tool.cjs path." >&2
    exit 1
fi
args=${2:-}
[ -n "$args" ] || args='{}'
printf '{"server":"justone-creation","tool":"%s","args":%s}' "$1" "$args" | node "$runtime" call
