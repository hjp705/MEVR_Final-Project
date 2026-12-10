#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.ComponentModel;
using System.IO;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

[DisallowMultipleComponent]
public sealed class FarmBirdPoseInput : MonoBehaviour
{
    private Process poseProcess;
    private Coroutine launch;

    private void OnEnable()
    {
        launch = StartCoroutine(LaunchIfNeeded());
    }

    private IEnumerator LaunchIfNeeded()
    {
        // Let a manually started pose server send a frame before opening the same camera.
        yield return new WaitForSecondsRealtime(0.75f);
        var receiver = GetComponent<BirdPose.PoseReceiver>();
        if (receiver && receiver.IsListening && !receiver.IsConnected)
            StartPoseProcess();
    }

    private void Update()
    {
        if (poseProcess == null || !poseProcess.HasExited) return;
        if (poseProcess.ExitCode != 0)
            Debug.LogWarning($"Bird pose server exited with code {poseProcess.ExitCode}.", this);
        poseProcess.Dispose();
        poseProcess = null;
    }

    private void StartPoseProcess()
    {
        string script = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "pose_server.py"));
        if (!File.Exists(script))
        {
            Debug.LogWarning($"Bird pose script not found at {script}.", this);
            return;
        }

        string python = Environment.GetEnvironmentVariable("BIRD_POSE_PYTHON");
        var start = new ProcessStartInfo
        {
            FileName = string.IsNullOrWhiteSpace(python) ? "python.exe" : python,
            Arguments = $"\"{script}\"",
            WorkingDirectory = Path.GetDirectoryName(script),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };

        var process = new Process { StartInfo = start };
        process.ErrorDataReceived += (_, line) =>
        {
            if (!string.IsNullOrWhiteSpace(line.Data))
                Debug.LogWarning($"[Bird pose Python] {line.Data}");
        };
        try
        {
            process.Start();
            poseProcess = process;
            process.BeginErrorReadLine();
        }
        catch (Win32Exception exception)
        {
            process.Dispose();
            Debug.LogWarning($"Could not start bird pose Python. {exception.Message} Set BIRD_POSE_PYTHON to python.exe if needed.", this);
        }
    }

    private void StopPoseProcess()
    {
        if (poseProcess == null) return;
        try
        {
            if (!poseProcess.HasExited)
            {
                poseProcess.Kill();
                poseProcess.WaitForExit(1000);
            }
        }
        catch (Win32Exception exception)
        {
            Debug.LogWarning($"Could not stop bird pose Python. {exception.Message}", this);
        }
        catch (InvalidOperationException)
        {
            // The process exited after the status check.
        }
        finally
        {
            poseProcess.Dispose();
            poseProcess = null;
        }
    }

    private void OnDisable()
    {
        if (launch != null) StopCoroutine(launch);
        StopPoseProcess();
    }
}
#endif
