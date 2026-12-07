#!/usr/bin/env python3
"""
fake_sender.py - sends a synthetic skeleton to Unity (no camera / YOLO needed).
Use it to test the whole Unity side: gestures, calibration, off-screen joints.

Cycle (each phase ~4 s):
  1 arms out, gliding      2 flapping          3 lean right       4 lean left
  5 propeller (dash)       6 wrists off-screen 7 wrists lost      8 nobody in view
Press Ctrl+C to stop.   python fake_sender.py [--port 5005] [--fps 30]
"""
import argparse
import math
import random
import socket
import struct
import time

NUM_KP = 17
FMT = "<IffB" + "f" * (NUM_KP * 3)
W, H = 640.0, 480.0
ASPECT = W / H
PHASE_LEN = 4.0
NAMES = ["glide", "flap", "lean right", "lean left", "propeller",
         "wrists off-screen", "wrists lost", "nobody"]


def rot(v, th):
    c, s = math.cos(th), math.sin(th)
    return (v[0] * c - v[1] * s, v[0] * s + v[1] * c)


def build(phase, t):
    """Returns (present, kp[17][3]) in the MIRRORED unit-height space, then converted to image space."""
    S = 0.27                      # shoulder width in unit-height space
    hip = (ASPECT * 0.5, 0.80)
    sh_c = (ASPECT * 0.5, 0.80 - 1.3 * S)
    roll = 0.0
    if phase == 2:
        roll = math.radians(18)
    elif phase == 3:
        roll = math.radians(-18)

    def R(p):  # rotate around the hips (clockwise on screen for +roll)
        d = rot((p[0] - hip[0], p[1] - hip[1]), roll)
        return (hip[0] + d[0], hip[1] + d[1])

    pts = {}
    pts[11] = (hip[0] - 0.5 * S * 0.8, hip[1])
    pts[12] = (hip[0] + 0.5 * S * 0.8, hip[1])
    pts[5] = R((sh_c[0] - 0.5 * S, sh_c[1]))
    pts[6] = R((sh_c[0] + 0.5 * S, sh_c[1]))
    pts[0] = R((sh_c[0], sh_c[1] - 0.6 * S))
    pts[1] = (pts[0][0] - 0.1 * S, pts[0][1] - 0.1 * S)
    pts[2] = (pts[0][0] + 0.1 * S, pts[0][1] - 0.1 * S)
    pts[3] = (pts[0][0] - 0.35 * S, pts[0][1])
    pts[4] = (pts[0][0] + 0.35 * S, pts[0][1])
    pts[13] = (pts[11][0], pts[11][1] + 1.4 * S)
    pts[14] = (pts[12][0], pts[12][1] + 1.4 * S)
    pts[15] = (pts[13][0], pts[13][1] + 1.4 * S)
    pts[16] = (pts[14][0], pts[14][1] + 1.4 * S)

    for side in (0, 1):           # 0 = left (index 5, screen left), 1 = right
        sh = pts[5 + side]
        out = -1.0 if side == 0 else 1.0
        e_i, w_i = 7 + side, 9 + side
        if phase == 1:            # flapping 2 Hz, +-60 deg
            phi = math.radians(60) * math.sin(2 * math.pi * 2.0 * t)
        elif phase in (5, 6):
            phi = math.radians(10)
        else:
            phi = math.radians(5)
        if phase == 4:            # propeller: bent elbow, forearm spins 2 rev/s
            el = (sh[0] + out * 0.7 * S, sh[1] + 0.25 * S)
            a = 2 * math.pi * 2.0 * t * out
            wr = (el[0] + 0.75 * S * math.cos(a), el[1] + 0.75 * S * math.sin(a))
        else:
            el = (sh[0] + out * 0.75 * S * math.cos(phi), sh[1] - 0.75 * S * math.sin(phi))
            wr = (sh[0] + out * 1.5 * S * math.cos(phi), sh[1] - 1.5 * S * math.sin(phi))
        if phase == 5:            # wrists beyond the frame edge
            wr = (ASPECT * (1.12 if side == 1 else -0.12), sh[1] + 0.1)
        pts[e_i], pts[w_i] = el, wr

    kp = []
    for i in range(NUM_KP):
        x, y = pts[i]
        conf = 0.9
        if phase == 5 and i in (9, 10):
            conf = 0.3
        if phase == 6 and i in (9, 10):
            conf = 0.05
            x, y = random.random() * ASPECT, random.random()
        x += random.gauss(0, 0.002)
        y += random.gauss(0, 0.002)
        x_img = 1.0 - x / ASPECT   # un-mirror -> what the camera would see
        kp.append((x_img, y, conf))
    return phase != 7, kp


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5005)
    ap.add_argument("--fps", type=float, default=30.0)
    args = ap.parse_args()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    seq, t0, last_phase = 0, time.time(), -1
    while True:
        t = time.time() - t0
        phase = int(t // PHASE_LEN) % len(NAMES)
        if phase != last_phase:
            print("phase:", NAMES[phase])
            last_phase = phase
        present, kp = build(phase, t)
        flat = [v for p in kp for v in p] if present else [0.0] * (NUM_KP * 3)
        sock.sendto(struct.pack(FMT, seq, W, H, 1 if present else 0, *flat), (args.host, args.port))
        seq += 1
        time.sleep(1.0 / args.fps)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
