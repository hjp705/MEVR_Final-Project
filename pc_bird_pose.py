from pathlib import Path
import time
import socket
import json
import sys

if sys.platform == "win32":
    # A manually started session and Unity must not open the camera at the same time.
    import ctypes
    create_mutex = ctypes.WinDLL("kernel32", use_last_error=True).CreateMutexW
    create_mutex.argtypes = (ctypes.c_void_p, ctypes.c_int, ctypes.c_wchar_p)
    create_mutex.restype = ctypes.c_void_p
    camera_lock = create_mutex(None, False, r"Local\FixedWingFarmBirdPoseCamera")
    lock_error = ctypes.get_last_error()
    if lock_error == 183:  # ERROR_ALREADY_EXISTS
        raise SystemExit(0)
    if not camera_lock:
        raise ctypes.WinError(lock_error)

import cv2
import numpy as np
from ultralytics import YOLO

model = YOLO(str(Path(__file__).with_name("yolo26n-pose.pt")))
UDP_IP = "127.0.0.1"
UDP_PORT = 5005
sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

cap = cv2.VideoCapture(0)
if not cap.isOpened():
    raise SystemExit("Could not open camera 0")
cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)

# --- 兩次「抱胸 -> 張開」解鎖狀態機 ---
is_locked = False
hug_open_count = 0          # 已完成的「抱胸->張開」次數 (目標: 2)
is_currently_hugging = False
last_seen_time = time.time()
LOST_TIMEOUT = 2.5          # 連肩膀都消失超過 2.5 秒才重置，避免近距離誤判重來

base_shoulder_y = None
prev_elbow_rel_y = None
smooth_turn, smooth_pitch = 0.0, 0.0
prev_time = time.time()

print("已啟動！請面對鏡頭做 2 次「雙手抱胸 -> 張開雙臂」以鎖定起飛，按 'q' 離開。")

while cap.isOpened():
    ret, frame = cap.read()
    if not ret:
        break

    frame = cv2.flip(frame, 1)
    h, w, _ = frame.shape
    now = time.time()
    dt = max(now - prev_time, 1e-3)
    prev_time = now

    results = model(frame, verbose=False, max_det=1)
    annotated = results[0].plot()

    key = cv2.waitKey(1) & 0xFF
    if key in (ord('q'), ord('Q'), 27):
        break

    shoulders_visible = False

    if results[0].keypoints is not None and len(results[0].keypoints.xy) > 0:
        kpts = results[0].keypoints.xy[0].cpu().numpy()
        confs = results[0].keypoints.conf[0].cpu().numpy()

        # 只要雙肩 (5, 6) 穩定偵測到，就視為玩家仍在場上（不會因手垂下而重置）
        if min(confs[[5, 6]]) > 0.5:
            shoulders_visible = True
            last_seen_time = now

            l_shoulder, r_shoulder = kpts[5], kpts[6]
            l_elbow, r_elbow = kpts[7], kpts[8]
            l_wrist, r_wrist = kpts[9], kpts[10]

            shoulder_width = np.linalg.norm(l_shoulder - r_shoulder) + 1e-6
            shoulder_center_y = (l_shoulder[1] + r_shoulder[1]) / 2.0

            # 檢查雙手腕是否也在畫面內（用於判斷抱胸/張開與揮翅）
            wrists_visible = min(confs[[9, 10]]) > 0.45
            elbows_visible = min(confs[[7, 8]]) > 0.45

            # ---------------------------------------------------
            # 階段 1：尚未鎖定 -> 偵測 2 次「抱胸 -> 張開」動作
            # ---------------------------------------------------
            if not is_locked:
                # 鎖定前維持純水平飛行訊號，小鳥不會亂歪
                sock.sendto(json.dumps({"is_locked": is_locked, "turn": 0.0, "pitch": 0.0, "boost": 1.0}).encode("utf-8"), (UDP_IP, UDP_PORT))

                status_hint = "Show both hands in frame"
                if wrists_visible:
                    wrist_dist = np.linalg.norm(l_wrist - r_wrist) / shoulder_width
                    # 鏡像畫面中，正常站姿 l_wrist.x < r_wrist.x；雙手交叉抱胸時會接近或交錯
                    crossed = l_wrist[0] > r_wrist[0]
                    hugging_now = (wrist_dist < 0.85) or crossed
                    spread_now = (wrist_dist > 1.35) and (not crossed)

                    if hugging_now:
                        is_currently_hugging = True
                        status_hint = "HUGGED! Now SPREAD arms!"
                    elif spread_now and is_currently_hugging:
                        # 完成一次「抱胸 -> 張開」循環
                        hug_open_count += 1
                        is_currently_hugging = False
                        status_hint = f"GOOD! ({hug_open_count}/2)"

                        if hug_open_count >= 2:
                            # 第 2 次張開瞬間：正式鎖定當前肩膀高度為水平基準！
                            base_shoulder_y = shoulder_center_y
                            is_locked = True
                            if elbows_visible:
                                prev_elbow_rel_y = ((l_elbow[1] + r_elbow[1]) / 2.0 - shoulder_center_y) / shoulder_width
                    else:
                        status_hint = "HUG yourself, then SPREAD!"

                # 在畫面上顯示解鎖進度條與提示
                cv2.putText(annotated, f"HUG & SPREAD TWICE TO FLY: {hug_open_count} / 2",
                            (25, 45), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 255, 255), 2)
                cv2.putText(annotated, status_hint,
                            (25, 85), cv2.FONT_HERSHEY_SIMPLEX, 0.75, (255, 220, 0), 2)

            # ---------------------------------------------------
            # 階段 2：已鎖定 -> 正式體感飛行控制
            # ---------------------------------------------------
            else:
                # A. 左右轉向 (Turn)：雙肩傾斜角度
                dx = r_shoulder[0] - l_shoulder[0]
                dy = r_shoulder[1] - l_shoulder[1]
                roll_angle = np.degrees(np.arctan2(dy, dx))
                raw_turn = float(np.clip(roll_angle / 30.0, -1.0, 1.0)) if abs(roll_angle) > 6.0 else 0.0

                # B. 上下俯仰 (Pitch)：肩膀高度相對於鎖定基準線
                pitch_offset = (base_shoulder_y - shoulder_center_y) / shoulder_width
                if abs(pitch_offset) < 0.12:
                    raw_pitch = 0.0
                    base_shoulder_y = 0.995 * base_shoulder_y + 0.005 * shoulder_center_y
                else:
                    raw_pitch = float(np.clip(pitch_offset * 1.5, -1.0, 1.0))

                smooth_turn = 0.7 * smooth_turn + 0.3 * raw_turn
                smooth_pitch = 0.7 * smooth_pitch + 0.3 * raw_pitch

                # C. 加速與拍翅 (Boost / Flap)：手腕或手肘若暫時出框則維持 1.0 平飛，不會重置
                boost = 1.0
                state_label = "GLIDE"

                if wrists_visible:
                    wrist_dist = np.linalg.norm(l_wrist - r_wrist) / shoulder_width
                    is_tucked = (wrist_dist < 0.75) or (l_wrist[0] > r_wrist[0])
                    if is_tucked and smooth_pitch < -0.15:
                        boost = 2.0
                        state_label = "DIVE BOOST!"

                if boost == 1.0 and elbows_visible:
                    elbow_center_y = (l_elbow[1] + r_elbow[1]) / 2.0
                    elbow_rel_y = (elbow_center_y - shoulder_center_y) / shoulder_width
                    flap_speed = abs(elbow_rel_y - prev_elbow_rel_y) / dt if prev_elbow_rel_y is not None else 0.0
                    prev_elbow_rel_y = elbow_rel_y
                    if flap_speed > 2.2:
                        boost = 1.6
                        state_label = "FLAP!"
                else:
                    prev_elbow_rel_y = None

                # 畫出鎖定的水平基準綠線
                cv2.line(annotated, (0, int(base_shoulder_y)), (w, int(base_shoulder_y)), (0, 255, 0), 2)

                payload = json.dumps({
                    "is_locked": True,
                    "is_hugging": state_label == "DIVE BOOST!",
                    "turn": round(smooth_turn, 3),
                    "pitch": round(smooth_pitch, 3),
                    "boost": round(boost, 2)
                }).encode("utf-8")
                sock.sendto(payload, (UDP_IP, UDP_PORT))

                cv2.putText(annotated, f"LOCKED | {state_label}", (15, 35),
                            cv2.FONT_HERSHEY_SIMPLEX, 0.75, (0, 255, 0), 2)
                cv2.putText(annotated, f"Turn: {smooth_turn:+.2f} | Pitch: {smooth_pitch:+.2f} | Boost: {boost:.1f}x",
                            (15, 68), cv2.FONT_HERSHEY_SIMPLEX, 0.65, (0, 255, 0), 2)

    # 只有連「雙肩」都完全離開畫面超過 2.5 秒，才重置解鎖狀態
    if not shoulders_visible:
        if now - last_seen_time > LOST_TIMEOUT:
            is_locked = False
            hug_open_count = 0
            is_currently_hugging = False
            smooth_turn = smooth_pitch = 0.0
            prev_elbow_rel_y = None
            sock.sendto(json.dumps({"is_locked": is_locked, "turn": 0.0, "pitch": 0.0, "boost": 1.0}).encode("utf-8"), (UDP_IP, UDP_PORT))
            cv2.putText(annotated, "STEP BACK & HUG-SPREAD 2X", (35, h // 2),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.85, (0, 165, 255), 2)
        elif is_locked:
            # 2.5 秒緩衝期間維持水平滑翔，避免瞬間遮擋就中斷
            sock.sendto(json.dumps({"is_locked": is_locked, "turn": 0.0, "pitch": 0.0, "boost": 1.0}).encode("utf-8"), (UDP_IP, UDP_PORT))

    cv2.imshow("Bird Pose Controller", annotated)

cap.release()
cv2.destroyAllWindows()