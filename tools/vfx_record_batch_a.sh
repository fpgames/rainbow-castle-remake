#!/usr/bin/env bash
# Batch A（一/二/三级火焰 + 一/二/三级爆炸）确定性 1080p 30fps 实机录屏。
#
# 用法（在仓库根目录执行）：
#   bash tools/vfx_record_batch_a.sh <输出目录(相对仓库根)> [01 02 03 04 05 06]
#   COMPILE=1 bash tools/vfx_record_batch_a.sh ...   # 录制前先刷新并等待重新编译
#
# 全程只用 Unity 引擎内录屏命令（rc battle_sandbox_record），不截桌面。
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT" || exit 1
export UNITY_PROJECT_PATH=./unity

OUT="${1:-project-hub/screenshots/batch_a_verify}"
shift || true
KEYS=("$@")
if [ ${#KEYS[@]} -eq 0 ]; then KEYS=(01 02 03 04 05 06); fi

# key | 子目录 | 舞台 bg | 敌人 | 技能 id | 帧数
spec() {
  case "$1" in
    01) echo "01_fire_ball|1|35,34,31,42|40|64" ;;
    02) echo "02_fire_ring|8|48,34,42|41|68" ;;
    03) echo "03_fire_pillar|2|43,37,40|42|76" ;;
    04) echo "04_explosion_lv1|1|35,34,31,42|50|72" ;;
    05) echo "05_explosion|3|15,14,12|51|72" ;;
    06) echo "06_mega_explosion|7|15,14,12|52|92" ;;
    *) echo "" ;;
  esac
}

field() { unity command editor status 2>/dev/null | grep -E "^$1:" | awk '{print $2}'; }

wait_ready() {
  for _ in $(seq 1 90); do
    if [ "$(field status)" = "ready" ] && [ "$(field compiling)" = "false" ]; then return 0; fi
    sleep 2
  done
  return 1
}

[ "$(field playMode)" = "stopped" ] || { echo "Editor unavailable or busy" >&2; exit 1; }
if [ "${COMPILE:-0}" = "1" ]; then
  before="$(field codeLoadCount)"
  unity command editor invoke_menu --path "Assets/Refresh" >/dev/null 2>&1
  sleep 3
  unity command script recompile >/dev/null 2>&1
  sleep 4
  wait_ready
  after="$(field codeLoadCount)"
  failed="$(unity command console get --level error --tail 1 2>/dev/null | grep -o '"compilationFailed":[a-z]*')"
  echo "compile: codeLoadCount ${before} -> ${after} ${failed}"
  if echo "$failed" | grep -q true; then
    unity command console get --level error --tail 12 2>/dev/null | grep -o '"message":"[^"]*"' | sort -u | head -20
    exit 2
  fi
fi

unity command console clear >/dev/null 2>&1
unity command rc battle_sandbox_open >/dev/null 2>&1
sleep 2
if [ "$(field playMode)" != "playing" ]; then
  unity command editor.playmode start >/dev/null 2>&1
  for _ in $(seq 1 40); do [ "$(field playMode)" = "playing" ] && break; sleep 1; done
  [ "$(field playMode)" = "playing" ] || exit 2
  sleep 3
fi
trap 'unity command editor.playmode stop >/dev/null 2>&1' EXIT

for k in "${KEYS[@]}"; do
  s="$(spec "$k")"
  [ -z "$s" ] && { echo "unknown key $k"; continue; }
  IFS='|' read -r sub bg enemies skill frames <<<"$s"
  dir="$OUT/$sub"
  if [ -e "$dir" ]; then echo "Already exists: $dir. Choose a new output directory." >&2; exit 1; fi
  mkdir -p "$dir"
  unity command rc battle_sandbox_start --preset qa_ultimate_showcase --bg "$bg" --enemies "$enemies" \
    --enemy-hp-override 6000 --hide-ui true >/dev/null 2>&1
  sleep 3
  unity command rc battle_sandbox_record --output-dir "../$dir" --fps 30 --max-frames "$frames" \
    --script "skill:$skill:0" >/dev/null 2>&1
  ok=0
  for _ in $(seq 1 120); do
    if [ -f "$dir/DONE.txt" ]; then ok=1; break; fi
    sleep 1
  done
  if [ "$ok" != 1 ]; then echo "Failed to record $sub" >&2; exit 3; fi
  n=$(ls "$dir" 2>/dev/null | grep -c '^f_')
  echo "$sub: done=$ok frames=$n $(head -c 90 "$dir/DONE.txt" 2>/dev/null | tr -d '\r\n')"
done

trap - EXIT
unity command editor.playmode stop >/dev/null 2>&1
sleep 2
unity command console get --level error --tail 6 2>/dev/null | grep -o '"groundTruth":.*' | head -1
unity command console get --level error --tail 6 2>/dev/null | grep -o '"message":"[^"]\{0,260\}' | sort -u | head -8
