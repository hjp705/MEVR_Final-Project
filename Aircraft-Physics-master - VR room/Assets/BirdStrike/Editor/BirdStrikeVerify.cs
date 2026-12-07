using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BirdStrikeVerify
{
    private const string MarineScene = "Assets/Aircraft Physics/Example/Scenes/Cessna 172 - Marine.unity";
    private const string FarmScene = "Assets/Farm Field/Farm Field - Fixed Wing.unity";

    [MenuItem("Bird Strike/Validate LAN Configuration")]
    public static void Check() => CheckScene(MarineScene);

    public static void CheckFarm() => CheckScene(FarmScene);

    private static void CheckScene(string scene)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new OperationCanceledException("Cancelled to preserve unsaved scenes");
        EditorSceneManager.OpenScene(scene);
        var connections = UnityEngine.Object.FindObjectsByType<NetworkConnection>(FindObjectsSortMode.None);
        if (connections.Length != 1 || connections[0].port != 7777) throw new Exception("Expected one LAN connection on 7777");
        if (GameObject.Find("Aircraft") == null || GameObject.Find("BirdRoot") == null) throw new Exception("Missing synchronized roots");
        if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64) throw new Exception("Quest requires ARM64");
        if (!PlayerSettings.Android.forceInternetPermission) throw new Exception("Missing Internet permission");
        if (scene == FarmScene)
        {
            var view = UnityEngine.Object.FindFirstObjectByType<FieldOperatorView>();
            var pilot = UnityEngine.Object.FindFirstObjectByType<AirplaneController>();
            if (!view || !view.origin || !view.birdCamera || !view.operatorStation || !view.fpvMount ||
                !pilot || pilot.inputMode != AirplaneController.InputMode.Arduino)
                throw new Exception("Farm scene requires both cameras and Arduino controller mode");
        }
        Debug.Log("BIRDSTRIKE CONFIG CHECK PASSED");
    }
    [MenuItem("Bird Strike/Build Quest APK")]
    public static void BuildQuest() => BuildQuestScene(MarineScene, "Builds/BirdStrikeQuest.apk");

    [MenuItem("Bird Strike/Build Farm Quest APK")]
    public static void BuildFarmQuest()
    {
        var target = NamedBuildTarget.Android;
        string previousId = PlayerSettings.GetApplicationIdentifier(target);
        string previousName = PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(target, "com.defaultcompany.fixedwingfarm");
            PlayerSettings.productName = "Fixed Wing Farm";
            BuildQuestScene(FarmScene, "Builds/FarmQuest.apk");
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(target, previousId);
            PlayerSettings.productName = previousName;
        }
    }

    private static void BuildQuestScene(string scene, string output)
    {
        CheckScene(scene);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] {scene},
            locationPathName = Environment.GetEnvironmentVariable("BIRDSTRIKE_APK_PATH") ?? output,
            target = BuildTarget.Android,
            options = BuildOptions.Development
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Quest build failed: " + report.summary.result);
        Debug.Log("BIRDSTRIKE QUEST BUILD PASSED");
    }
}
