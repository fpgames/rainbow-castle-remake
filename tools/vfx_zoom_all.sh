#!/usr/bin/env bash
# 批量生成 6 招「定稿图局部 vs Unity 实机局部」放大对照。
# 用法: bash tools/vfx_zoom_all.sh <录制目录> [01帧 02帧 03帧 04帧 05帧 06帧]
D="${1:-project-hub/screenshots/batch_a_v17}"
F1=$(printf "%04d" "${2:-28}"); F2=$(printf "%04d" "${3:-32}"); F3=$(printf "%04d" "${4:-36}")
F4=$(printf "%04d" "${5:-30}"); F5=$(printf "%04d" "${6:-34}"); F6=$(printf "%04d" "${7:-50}")
mkdir -p "$D/cmp"
python tools/vfx_zoom_pair.py "$D/refs/01_nb3.png" "$D/01_fire_ball/f_$F1.png" "$D/cmp/zoom_01.jpg" --ref 0.04,0.22,0.30,0.68 --unity 0.05,0.24,0.31,0.70 --height 520
python tools/vfx_zoom_pair.py "$D/refs/02_nb3.png" "$D/02_fire_ring/f_$F2.png" "$D/cmp/zoom_02.jpg" --ref 0.08,0.10,0.44,0.86 --unity 0.10,0.14,0.46,0.90 --height 620
python tools/vfx_zoom_pair.py "$D/refs/03_nb3.png" "$D/03_fire_pillar/f_$F3.png" "$D/cmp/zoom_03.jpg" --ref 0.0,0.0,0.47,1.0 --unity 0.0,0.0,0.47,1.0 --height 640
python tools/vfx_zoom_pair.py "$D/refs/04_nb3.png" "$D/04_explosion_lv1/f_$F4.png" "$D/cmp/zoom_04.jpg" --ref 0.03,0.24,0.47,0.80 --unity 0.05,0.28,0.49,0.84 --height 440
python tools/vfx_zoom_pair.py "$D/refs/05_nb3.png" "$D/05_explosion/f_$F5.png" "$D/cmp/zoom_05.jpg" --ref 0.03,0.12,0.47,0.84 --unity 0.04,0.14,0.48,0.86 --height 520
python tools/vfx_zoom_pair.py "$D/refs/06_nb3.png" "$D/06_mega_explosion/f_$F6.png" "$D/cmp/zoom_06.jpg" --ref 0.0,0.02,0.52,0.90 --unity 0.07,0.0,0.59,0.88 --height 560
