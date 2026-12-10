#!/usr/bin/env python3
"""
pose_server.py  -  Webcam -> YOLO pose -> UDP -> Unity

UDP packet (little endian, 217 bytes), sent once per processed frame:
    uint32   seq
    float32  frame width  (px)
    float32  frame height (px)
    uint8    present      (1 = a person was found, 0 = nobody)
    17 x ( float32 x, float32 y, float32 conf )   COCO keypoint order

x / y are normalised to 0..1 of the UN-mirrored camera frame.
They are NOT clipped: a joint that YOLO places outside the picture
(e.g. a wrist beyond the edge of the frame) keeps its out-of-range value
and normally a lower confidence. Unity decides what to do with it.

Usage:
    python pose_server.py --show                 # preview window, camera 0
    python pose_server.py --camera 1 --imgsz 320
    python pose_server.py --device mps           # Apple Silicon
    python pose_server.py --device 0 --half      # NVIDIA GPU
"""
import argparse
import math
import socket
import struct
import sys
import threading
import time

import cv2
import numpy as np
from ultralytics import YOLO

NUM_KP = 17
PACKET_FMT = "<IffB" + "f" * (NUM_KP * 3)
PACKET_SIZE = struct.calcsize(PACKET_FMT)  # 217

SKELETON = [
    (5, 6), (5, 7), (7, 9), (6, 8), (8, 10), (5, 11), (6, 12), (11, 12),
    (11, 13), (13, 15), (12, 14), (14, 16), (0, 1), (0, 2), (1, 3), (2, 4),
]


class Camera:
    """Reads the camera in a background thread so we always process the NEWEST frame."""

    def __init__(self, source, width, height, fps, mjpg):
        try:
            src = int(source)
            backend = cv2.CAP_DSHOW if sys.platform.startswith("win") else cv2.CAP_ANY
            self.cap = cv2.VideoCapture(src, backend)
            self.is_file = False
        except ValueError:  # a video file path (handy for testing)
            self.cap = cv2.VideoCapture(source)
            self.is_file = True

        if not self.cap.isOpened():
            raise RuntimeError(f"Cannot open camera/source: {source}")

        if not self.is_file:
            if mjpg:
                self.cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))
            self.cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
            self.cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
            self.cap.set(cv2.CAP_PROP_FPS, fps)
            self.cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)

        self.file_delay = 1.0 / max(self.cap.get(cv2.CAP_PROP_FPS) or 30.0, 1.0)
        self.lock = threading.Lock()
        self.frame = None
        self.stamp = 0
        self.running = True
        self.thread = threading.Thread(target=self._loop, daemon=True)
        self.thread.start()

    def _loop(self):
        while self.running:
            ok, frame = self.cap.read()
            if not ok:
                if self.is_file:  # loop the video
                    self.cap.set(cv2.CAP_PROP_POS_FRAMES, 0)
                    continue
                time.sleep(0.01)
                continue
            with self.lock:
                self.frame = frame
                self.stamp += 1
            if self.is_file:
                time.sleep(self.file_delay)

    def read(self):
        with self.lock:
            return self.frame, self.stamp

    def release(self):
        self.running = False
        self.thread.join(timeout=1.0)
        self.cap.release()


def pick_person(boxes_xyxy, confs, w, h, prev_center):
    """Largest, most confident person; sticks to the previously tracked one."""
    best, best_score = -1, -1.0
    for i, (b, c) in enumerate(zip(boxes_xyxy, confs)):
        area = max(0.0, float(b[2] - b[0]) * float(b[3] - b[1])) / (w * h)
        score = area * float(c)
        if prev_center is not None:
            cx = (b[0] + b[2]) * 0.5 / w
            cy = (b[1] + b[3]) * 0.5 / h
            d2 = (cx - prev_center[0]) ** 2 + (cy - prev_center[1]) ** 2
            score *= 1.0 + 1.5 * math.exp(-d2 / (2 * 0.15 ** 2))
        if score > best_score:
            best, best_score = i, score
    return best


def draw_debug(frame, kp, present, kpt_conf):
    vis = frame.copy()
    if present:
        for a, b in SKELETON:
            if kp[a, 2] >= kpt_conf and kp[b, 2] >= kpt_conf:
                pa = (int(kp[a, 0] * vis.shape[1]), int(kp[a, 1] * vis.shape[0]))
                pb = (int(kp[b, 0] * vis.shape[1]), int(kp[b, 1] * vis.shape[0]))
                cv2.line(vis, pa, pb, (255, 200, 0), 2)
        for i in range(NUM_KP):
            p = (int(kp[i, 0] * vis.shape[1]), int(kp[i, 1] * vis.shape[0]))
            color = (0, 255, 0) if kp[i, 2] >= kpt_conf else (0, 0, 255)
            cv2.circle(vis, p, 4, color, -1)
    return cv2.flip(vis, 1)  # mirror so it behaves like a mirror


def parse_args():
    ap = argparse.ArgumentParser(description="YOLO pose -> UDP server for Unity")
    ap.add_argument("--model", default="yolo26n-pose.pt", help="pose weights (.pt / .onnx ...)")
    ap.add_argument("--camera", default="0", help="camera index or video file")
    ap.add_argument("--width", type=int, default=640)
    ap.add_argument("--height", type=int, default=480)
    ap.add_argument("--fps", type=int, default=30)
    ap.add_argument("--mjpg", action="store_true", help="request MJPG from the camera (higher fps on many webcams)")
    ap.add_argument("--imgsz", type=int, default=416, help="inference size, multiple of 32 (320 = fastest)")
    ap.add_argument("--conf", type=float, default=0.35, help="person detection confidence")
    ap.add_argument("--kpt-conf", type=float, default=0.4, help="only used for the preview colours")
    ap.add_argument("--device", default=None, help="cpu | mps | 0 (CUDA)")
    ap.add_argument("--half", action="store_true", help="FP16 (CUDA only)")
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5005)
    ap.add_argument("--show", action="store_true", help="preview window (q / Esc to quit)")
    return ap.parse_args()


def main():
    args = parse_args()

    kw = {}
    if args.device:
        kw["device"] = args.device
    if args.half:
        kw["half"] = True

    print(f"Loading {args.model} ...")
    model = YOLO(args.model)
    model.predict(np.zeros((args.height, args.width, 3), np.uint8),
                  imgsz=args.imgsz, verbose=False, **kw)  # warm-up

    cam = Camera(args.camera, args.width, args.height, args.fps, args.mjpg)
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    dest = (args.host, args.port)
    print(f"Sending to udp://{args.host}:{args.port}   (packet = {PACKET_SIZE} bytes)")

    seq = 0
    last_stamp = -1
    prev_center = None
    t_report = time.perf_counter()
    n_frames, infer_ms_sum = 0, 0.0

    try:
        while True:
            frame, stamp = cam.read()
            if frame is None or stamp == last_stamp:
                time.sleep(0.001)
                continue
            last_stamp = stamp
            h, w = frame.shape[:2]

            t0 = time.perf_counter()
            res = model.predict(frame, imgsz=args.imgsz, conf=args.conf,
                                max_det=5, verbose=False, **kw)[0]
            infer_ms_sum += (time.perf_counter() - t0) * 1000.0

            kp = np.zeros((NUM_KP, 3), np.float32)
            present = False
            if res.boxes is not None and len(res.boxes) > 0 and res.keypoints is not None:
                boxes = res.boxes.xyxy.cpu().numpy()
                confs = res.boxes.conf.cpu().numpy()
                idx = pick_person(boxes, confs, w, h, prev_center)
                if idx >= 0:
                    data = res.keypoints.data[idx].cpu().numpy()  # (17, 2 or 3), pixels
                    kp[:, 0] = data[:, 0] / w
                    kp[:, 1] = data[:, 1] / h
                    kp[:, 2] = data[:, 2] if data.shape[1] >= 3 else 1.0
                    b = boxes[idx]
                    prev_center = ((b[0] + b[2]) * 0.5 / w, (b[1] + b[3]) * 0.5 / h)
                    present = True
            if not present:
                prev_center = None

            packet = struct.pack(PACKET_FMT, seq & 0xFFFFFFFF, float(w), float(h),
                                 1 if present else 0, *kp.reshape(-1).tolist())
            try:
                sock.sendto(packet, dest)
            except OSError:
                pass  # Unity not listening yet - ignore
            seq += 1
            n_frames += 1

            if args.show:
                cv2.imshow("pose_server (mirrored preview)", draw_debug(frame, kp, present, args.kpt_conf))
                if cv2.waitKey(1) & 0xFF in (27, ord("q")):
                    break

            now = time.perf_counter()
            if now - t_report >= 2.0:
                fps = n_frames / (now - t_report)
                print(f"{fps:5.1f} fps | inference {infer_ms_sum / max(n_frames, 1):5.1f} ms | "
                      f"person: {'yes' if present else 'no'}")
                t_report, n_frames, infer_ms_sum = now, 0, 0.0
    except KeyboardInterrupt:
        pass
    finally:
        cam.release()
        cv2.destroyAllWindows()
        sock.close()


if __name__ == "__main__":
    main()
