#!/usr/bin/env bash
# Deletes the disposable Rust test server and the unit tests' build output.
# Pass --dry-run to only show what would be deleted.
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"

# Fixed on purpose: other Rust servers on this machine must never be touched.
test_data="/tmp/ultimatequeue-test"
targets=("$test_data" "$repo/tests/unit/bin" "$repo/tests/unit/obj")

server_is_running() {
    if command -v powershell.exe > /dev/null; then
        TEST_DATA="$(cygpath -w "$test_data")" powershell.exe -NoProfile -Command \
            'if (Get-Process RustDedicated -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$env:TEST_DATA\*" }) { exit 0 } else { exit 1 }'
    else
        pgrep -f "$test_data/.*RustDedicated" > /dev/null
    fi
}

if [[ -d "$test_data" ]] && server_is_running; then
    echo "The test server is still running. Stop it first, nothing was deleted." >&2
    exit 1
fi

found=false
for target in "${targets[@]}"; do
    if [[ -e "$target" ]]; then
        found=true
        du -sh "$target"
        [[ "${1:-}" == "--dry-run" ]] || rm -rf -- "$target"
    fi
done

if [[ "$found" == false ]]; then
    echo "Nothing to clean up."
elif [[ "${1:-}" == "--dry-run" ]]; then
    echo "Dry run, nothing was deleted."
else
    echo "Deleted."
fi
