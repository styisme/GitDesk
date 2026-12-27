#!/bin/sh
# GitDesk（Linux 移植版）启动器
DIR=$(dirname "$(readlink -f "$0")")
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH"
export GITDESK_GIT_EXE="${GITDESK_GIT_EXE:-$(command -v git 2>/dev/null || echo /usr/bin/git)}"

[ -z "${XAUTHORITY:-}" ] && [ -f "$HOME/.Xauthority" ] && export XAUTHORITY="$HOME/.Xauthority"
[ -z "${XDG_RUNTIME_DIR:-}" ] && [ -d "/run/user/$(id -u)" ] && export XDG_RUNTIME_DIR="/run/user/$(id -u)"
[ -e "$DIR/libSDL3.so" ] || ln -sf libSDL3.so.0 "$DIR/libSDL3.so" 2>/dev/null

LOG="${XDG_CACHE_HOME:-$HOME/.cache}/gitdesk/last-run.log"
mkdir -p "$(dirname "$LOG")" 2>/dev/null
{
  echo "=== $(date '+%F %T') 启动"
  echo "DISPLAY=${DISPLAY:-<空>} WAYLAND_DISPLAY=${WAYLAND_DISPLAY:-<空>} XAUTHORITY=${XAUTHORITY:-<空>} XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-<空>}"
  echo "DOTNET_ROOT=$DOTNET_ROOT git=$GITDESK_GIT_EXE"
} >> "$LOG" 2>/dev/null

"$DIR/GitDesk.Windows" "$@" >> "$LOG" 2>&1
rc=$?
echo "=== $(date '+%F %T') 退出 rc=$rc" >> "$LOG" 2>/dev/null
exit $rc
