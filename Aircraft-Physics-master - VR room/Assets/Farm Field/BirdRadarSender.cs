using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR_WIN
using System.ComponentModel;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
#endif

[DisallowMultipleComponent]
public sealed class BirdRadarSender : MonoBehaviour
{
    [Header("Raspberry Pi")]
    [Tooltip("Enter the IPv4 address of your Raspberry Pi to enable radar telemetry.")]
    public string rpiIP = "";
    [Range(1, 65535)] public int rpiPort = 5006;
    public bool autoStartReceiver;

    [Header("Scene references")]
    public Transform birdTransform;
    public Transform planeTransform;

    private const float SendInterval = 0.05f;
    private UdpClient udpClient;
    private IPEndPoint destination;
    private float nextSend;
    private bool sendFailed;
#if UNITY_EDITOR_WIN
    private Process sshProcess;
#endif

    private void OnEnable()
    {
        if (NetworkConnection.IsQuestClient || string.IsNullOrWhiteSpace(rpiIP)) return;
        if (!birdTransform || !planeTransform ||
            !IPAddress.TryParse(rpiIP, out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
            rpiPort < 1 || rpiPort > 65535)
        {
            Debug.LogWarning("Radar needs both scene references and a valid Raspberry Pi IPv4 address and port.", this);
            return;
        }

        try
        {
            destination = new IPEndPoint(address, rpiPort);
            udpClient = new UdpClient(AddressFamily.InterNetwork);
        }
        catch (SocketException exception)
        {
            Debug.LogWarning($"Could not open radar UDP socket. {exception.Message}", this);
            return;
        }

        nextSend = Time.unscaledTime;
        sendFailed = false;
#if UNITY_EDITOR_WIN
        if (autoStartReceiver) StartReceiver(address);
#endif
    }

    private void LateUpdate()
    {
        if (udpClient == null || !birdTransform || !planeTransform || Time.unscaledTime < nextSend) return;
        nextSend = Time.unscaledTime + SendInterval;

        Vector3 localPosition = birdTransform.InverseTransformPoint(planeTransform.position);
        float bearing = Mathf.Atan2(localPosition.x, localPosition.z) * Mathf.Rad2Deg;
        float distance = new Vector2(localPosition.x, localPosition.z).magnitude;
        float altitudeDifference = planeTransform.position.y - birdTransform.position.y;
        if (!float.IsFinite(bearing) || !float.IsFinite(distance) || !float.IsFinite(altitudeDifference))
            return;

        string json = string.Format(CultureInfo.InvariantCulture,
            @"{{""rel_angle"":{0:0.0},""distance"":{1:0.0},""alt_diff"":{2:0.0}}}",
            bearing, distance, altitudeDifference);
        byte[] payload = Encoding.UTF8.GetBytes(json);
        try
        {
            udpClient.Send(payload, payload.Length, destination);
            sendFailed = false;
        }
        catch (SocketException exception)
        {
            if (!sendFailed)
                Debug.LogWarning($"Could not send radar data to {destination}. {exception.Message}", this);
            sendFailed = true;
        }
    }

#if UNITY_EDITOR_WIN
    private void StartReceiver(IPAddress address)
    {
        // The remote shell waits for SSH stdin to close, then stops only its own radar child.
        const string remoteCommand = "python3 ~/rpi_ws/rpi-proj/rpi_ips_radar.py </dev/null >/dev/null & radar=$!; " +
            "trap 'kill $radar 2>/dev/null; wait $radar 2>/dev/null' EXIT; " +
            "trap 'exit 0' HUP INT TERM; read -r stop";
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "ssh.exe",
                Arguments = $"-T -o BatchMode=yes -o ConnectTimeout=5 -l rpi-class {address} \"{remoteCommand}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true
            }
        };
        process.ErrorDataReceived += (_, line) =>
        {
            if (!string.IsNullOrWhiteSpace(line.Data))
                Debug.LogWarning($"[Raspberry Pi radar] {line.Data}");
        };

        try
        {
            process.Start();
            sshProcess = process;
            process.BeginErrorReadLine();
        }
        catch (Win32Exception exception)
        {
            process.Dispose();
            Debug.LogWarning($"Could not start the Raspberry Pi radar over SSH. {exception.Message}", this);
        }
    }

    private void StopReceiver()
    {
        if (sshProcess == null) return;
        try
        {
            if (!sshProcess.HasExited)
            {
                sshProcess.StandardInput.Close();
                if (!sshProcess.WaitForExit(750)) sshProcess.Kill();
            }
        }
        catch (InvalidOperationException)
        {
            // SSH has already exited.
        }
        catch (System.IO.IOException exception)
        {
            Debug.LogWarning($"Could not close the radar SSH session. {exception.Message}", this);
        }
        catch (Win32Exception exception)
        {
            Debug.LogWarning($"Could not close the radar SSH session. {exception.Message}", this);
        }
        finally
        {
            sshProcess.Dispose();
            sshProcess = null;
        }
    }
#endif

    private void OnDisable()
    {
        udpClient?.Dispose();
        udpClient = null;
#if UNITY_EDITOR_WIN
        StopReceiver();
#endif
    }
}
