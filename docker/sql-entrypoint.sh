#!/bin/bash
# Preserve CU21's startup stages; fix signal delivery without changing the image.
# Compose's init process reaps orphaned grandchildren. We own/wait our children.
# Do not use set -e: wait legitimately returns >128 when a trap interrupts it.

sql_pid=
setup_pid=
stop_requested=0
signal_generation=0

forward_signal() {
    stop_requested=1
    ((signal_generation+=1))
    if [[ -n "$setup_pid" ]]; then
        # setsid isolates custom setup, including any sqlcmd/sleep descendants.
        kill -s "$1" -- "-$setup_pid" 2>/dev/null || true
    fi
    if [[ -n "$sql_pid" ]]; then
        printf 'PetHotel SQL wrapper: forwarding %s to watchdog PID %s\n' "$1" "$sql_pid"
        kill -s "$1" "$sql_pid" 2>/dev/null || true
    fi
}

wait_for_child() {
    local child="$1" result generation
    while true; do
        generation=$signal_generation
        wait "$child"
        result=$?
        # Retrieve the actual child status even if it exits during the trap.
        if (( generation == signal_generation )); then
            return "$result"
        fi
    done
}

cleanup() {
    local result=$?
    trap - EXIT
    trap '' TERM INT
    if [[ -n "$setup_pid" ]]; then
        kill -TERM -- "-$setup_pid" 2>/dev/null || true
        wait_for_child "$setup_pid"
    fi
    if [[ -n "$sql_pid" ]]; then
        kill -TERM "$sql_pid" 2>/dev/null || true
        wait_for_child "$sql_pid"
    fi
    exit "$result"
}

trap 'forward_signal TERM' TERM
trap 'forward_signal INT' INT
trap cleanup EXIT

if [[ ! -x /opt/mssql/bin/permissions_check.sh ]]; then
    printf 'SQL Server permissions check is missing.\n' >&2
    exit 1
fi
/opt/mssql/bin/permissions_check.sh
result=$?
if (( result != 0 )); then exit "$result"; fi

# Source this exactly as Microsoft's launcher does, preserving exported setup state.
source /opt/mssql/bin/init_custom_setup.sh
result=$?
if (( result != 0 )); then exit "$result"; fi
if (( stop_requested )); then exit 143; fi

if (( $# == 0 )); then set -- /opt/mssql/bin/sqlservr; fi
"$@" &
sql_pid=$!
# Cover a signal arriving between fork and recording the watchdog PID.
if (( stop_requested )); then
    forward_signal TERM
else
    setsid /opt/mssql/bin/run_custom_setup.sh &
    setup_pid=$!
    if (( stop_requested )); then forward_signal TERM; fi
fi

# Do not leave setup waiting forever if SQL exits, or leave SQL alive if setup fails.
while [[ -n "$setup_pid" ]]; do
    if ! kill -0 "$sql_pid" 2>/dev/null; then
        wait_for_child "$sql_pid"; result=$?; sql_pid=
        exit "$result"
    fi
    if ! kill -0 "$setup_pid" 2>/dev/null; then
        wait_for_child "$setup_pid"; result=$?; setup_pid=
        if (( result != 0 )); then exit "$result"; fi
        break
    fi
    completed=
    wait -n -p completed "$sql_pid" "$setup_pid"
    result=$?
    if [[ "${completed:-}" == "$sql_pid" ]]; then
        sql_pid=
        exit "$result"
    elif [[ "${completed:-}" == "$setup_pid" ]]; then
        setup_pid=
        if (( result != 0 )); then exit "$result"; fi
    fi
    # Otherwise a trap interrupted wait; re-evaluate the recorded children.
done

wait_for_child "$sql_pid"
result=$?
sql_pid=
printf 'PetHotel SQL wrapper: watchdog exited with status %s\n' "$result"
exit "$result"
