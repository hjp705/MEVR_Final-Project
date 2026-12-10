using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class RpiAutoStarter
{
    private static Process sshProcess;

    private const string RpiHost = "rpi-class@192.168.222.222";
    private const string RpiStartCmd = "python3 ~/rpi_ws/rpi-proj/rpi_ips_radar.py";
    private const string RpiStopCmd = "pkill -f rpi_ips_radar.py || true";

    static RpiAutoStarter()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.quitting += StopRemoteRadar;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            StartRemoteRadar();
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            StopRemoteRadar();
        }
    }

    private static void StartRemoteRadar()
    {
        if (sshProcess != null && !sshProcess.HasExited) return;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "ssh",
                Arguments = $"-o BatchMode=yes -o ConnectTimeout=5 {RpiHost} \"{RpiStartCmd}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };

            sshProcess = Process.Start(psi);
            Debug.Log($"[RpiAutoStarter] 已通知樹莓派啟動：{RpiStartCmd}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[RpiAutoStarter] 遠端啟動失敗：{ex.Message}");
        }
    }

    private static void StopRemoteRadar()
    {
        try
        {
            var stopPsi = new ProcessStartInfo
            {
                FileName = "ssh",
                Arguments = $"-o BatchMode=yes -o ConnectTimeout=3 {RpiHost} \"{RpiStopCmd}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            Process.Start(stopPsi)?.WaitForExit(2000);
        }
        catch { }

        if (sshProcess != null)
        {
            try { if (!sshProcess.HasExited) sshProcess.Kill(); } catch { }
            sshProcess.Dispose();
            sshProcess = null;
        }
    }
}