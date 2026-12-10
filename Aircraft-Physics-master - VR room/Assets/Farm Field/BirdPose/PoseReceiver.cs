using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace BirdPose
{
    /// <summary>One decoded packet from pose_server.py. x/y are 0..1 of the UN-mirrored camera image, z = confidence.</summary>
    public struct PoseFrame
    {
        public uint seq;
        public float width, height;
        public bool present;
        public Vector3[] kp;
    }

    /// <summary>Listens for UDP packets on a background thread and keeps only the newest one.</summary>
    public class PoseReceiver : MonoBehaviour
    {
        public const int PacketSize = 13 + Kp.Count * 3 * 4; // 217 bytes

        [Tooltip("Must match --port of pose_server.py")]
        public int port = 5005;
        [Tooltip("ON = only accept packets from this computer (no Windows firewall prompt).")]
        public bool localOnly = true;

        public bool IsConnected => PacketsReceived > 0 && Time.realtimeSinceStartup - LastPacketRealtime < 1.5f;
        public bool IsListening => client != null;
        public long PacketsReceived { get; private set; }
        public float LastPacketRealtime { get; private set; }

        UdpClient client;
        Thread thread;
        volatile bool running;
        readonly object gate = new object();
        byte[] latest;

        void OnEnable()
        {
            try
            {
                var ep = new IPEndPoint(localOnly ? IPAddress.Loopback : IPAddress.Any, port);
                client = new UdpClient(ep);
                running = true;
                UdpClient listener = client;
                thread = new Thread(() => Loop(listener)) { IsBackground = true, Name = "BirdPose UDP" };
                thread.Start();
            }
            catch (Exception e)
            {
                Debug.LogError($"[PoseReceiver] Cannot listen on UDP port {port}: {e.Message}");
            }
        }

        void OnDisable()
        {
            running = false;
            try { client?.Close(); } catch { /* ignore */ }
            client = null;
            thread?.Join(300);
            thread = null;
        }

        void Loop(UdpClient listener)
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    byte[] data = listener.Receive(ref remote);
                    if (data.Length == PacketSize)
                    {
                        lock (gate) { latest = data; }
                    }
                }
                catch (ObjectDisposedException) { break; }
                catch (SocketException)
                {
                    if (!running) break;
                    Thread.Sleep(10);
                }
            }
        }

        /// <summary>Main thread only. Returns true when a packet newer than the last call is available.</summary>
        public bool TryGetNewFrame(ref PoseFrame f)
        {
            byte[] data;
            lock (gate)
            {
                if (latest == null) return false;
                data = latest;
                latest = null;
            }

            if (f.kp == null || f.kp.Length != Kp.Count) f.kp = new Vector3[Kp.Count];
            f.seq = BitConverter.ToUInt32(data, 0);
            f.width = BitConverter.ToSingle(data, 4);
            f.height = BitConverter.ToSingle(data, 8);
            f.present = data[12] != 0;

            int o = 13;
            for (int i = 0; i < Kp.Count; i++)
            {
                f.kp[i] = new Vector3(
                    BitConverter.ToSingle(data, o),
                    BitConverter.ToSingle(data, o + 4),
                    BitConverter.ToSingle(data, o + 8));
                o += 12;
            }

            PacketsReceived++;
            LastPacketRealtime = Time.realtimeSinceStartup;
            return true;
        }
    }
}
