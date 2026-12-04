using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BirdStrikeVerify
{
    [MenuItem("Bird Strike/Validate LAN Configuration")]
    public static void Check()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new OperationCanceledException("Cancelled to preserve unsaved scenes");
        EditorSceneManager.OpenScene("Assets/Aircraft Physics/Example/Scenes/Cessna 172 - Marine.unity");
        var connections = UnityEngine.Object.FindObjectsByType<NetworkConnection>(FindObjectsSortMode.None);
        if (connections.Length != 1 || connections[0].port != 7777) throw new Exception("Expected one LAN connection on 7777");
        if (GameObject.Find("Aircraft") == null || GameObject.Find("BirdRoot") == null) throw new Exception("Missing synchronized roots");
        if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64) throw new Exception("Quest requires ARM64");
        if (!PlayerSettings.Android.forceInternetPermission) throw new Exception("Missing Internet permission");
        Debug.Log("BIRDSTRIKE CONFIG CHECK PASSED");
    }
    [MenuItem("Bird Strike/Build Quest APK")]
    public static void BuildQuest()
    {
        Check();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] {"Assets/Aircraft Physics/Example/Scenes/Cessna 172 - Marine.unity"},
            locationPathName = Environment.GetEnvironmentVariable("BIRDSTRIKE_APK_PATH") ?? "Builds/BirdStrikeQuest.apk",
            target = BuildTarget.Android,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Quest build failed: " + report.summary.result);
        Debug.Log("BIRDSTRIKE QUEST BUILD PASSED");
    }
}
