using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class PoseServerAutoLauncher
{
    private static Process poseProcess;

    // 找出專案根目錄（假設結構為：<RepoRoot>/<UnityProject>/Assets）
    private static string RepoRoot
    {
        get
        {
            // Application.dataPath => <RepoRoot>/<UnityProject>/Assets
            // Parent 1 => <UnityProject>
            // Parent 2 => <RepoRoot>
            DirectoryInfo assetsDir = new DirectoryInfo(Application.dataPath);
            string repoRoot = assetsDir.Parent?.Parent?.FullName;
            return !string.IsNullOrEmpty(repoRoot) ? repoRoot : assetsDir.Parent?.FullName ?? Application.dataPath;
        }
    }

    private static string PythonExePath
    {
        get
        {
            // 1. 優先檢查 RepoRoot 下的 .venv（Windows / macOS / Linux）
            string venvWin = Path.Combine(RepoRoot, ".venv", "Scripts", "python.exe");
            if (File.Exists(venvWin)) return venvWin;

            string venvUnix = Path.Combine(RepoRoot, ".venv", "bin", "python");
            if (File.Exists(venvUnix)) return venvUnix;

            // 2. 退回系統 PATH 中的 python / python3
            return Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3";
        }
    }

    private static string PoseScriptPath
    {
        get
        {
            // 依目前 repo 根目錄直接放 pose_server.py 的結構組合路徑
            string rootScript = Path.Combine(RepoRoot, "pose_server.py");
            if (File.Exists(rootScript)) return rootScript;

            // 若未來搬到 python/ 子資料夾也順便相容
            string subScript = Path.Combine(RepoRoot, "python", "pose_server.py");
            return subScript;
        }
    }

    static PoseServerAutoLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.quitting += StopPoseServer;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            StartPoseServer();
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            StopPoseServer();
        }
    }

    private static void StartPoseServer()
    {
        if (poseProcess != null && !poseProcess.HasExited) return;

        string scriptPath = PoseScriptPath;
        if (!File.Exists(scriptPath))
        {
            Debug.LogWarning($"[PoseLauncher] 找不到 pose_server.py：{scriptPath}");
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = PythonExePath,
                Arguments = $"\"{scriptPath}\"",
                WorkingDirectory = Path.GetDirectoryName(scriptPath),
                UseShellExecute = true,
                CreateNoWindow = false
            };

            poseProcess = Process.Start(psi);
            Debug.Log($"[PoseLauncher] 已啟動 {scriptPath} (使用 Python: {PythonExePath})");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[PoseLauncher] 啟動失敗：{ex.Message}");
        }
    }

    private static void StopPoseServer()
    {
        if (poseProcess == null) return;

        try
        {
            if (!poseProcess.HasExited)
            {
                poseProcess.Kill();
                poseProcess.WaitForExit(2000);
                Debug.Log("[PoseLauncher] 已停止 pose_server.py");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PoseLauncher] 停止時發生例外：{ex.Message}");
        }
        finally
        {
            poseProcess.Dispose();
            poseProcess = null;
        }
    }
}