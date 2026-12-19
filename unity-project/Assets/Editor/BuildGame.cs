// Build headless Unity asli:
//   Unity -batchmode -quit -projectPath . -executeMethod BuildGame.BuildAndroid
//   Unity -batchmode -quit -projectPath . -executeMethod BuildGame.BuildLinux
//   Unity -batchmode -quit -projectPath . -executeMethod BuildGame.BuildWebGL
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildGame
{
    static string[] PrepareScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var go = new GameObject("AmbulanceGame");
        go.AddComponent<AmbulanceGame>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        return new[] { "Assets/Scenes/Main.unity" };
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Dani";
        PlayerSettings.productName = "Ambulance Simulator";
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/icon.png");
        if (icon != null)
        {
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, new[] { icon });
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, new[] { icon });
        }
    }

    public static void BuildAndroid()
    {
        ConfigurePlayer();
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "id.dani.ambulancesimulator");
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        Directory.CreateDirectory("Build/Android");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = PrepareScene(),
            locationPathName = "Build/Android/ambulance-simulator-unity.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        Debug.Log("BUILD ANDROID: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    public static void BuildLinux()
    {
        ConfigurePlayer();
        Directory.CreateDirectory("Build/Linux");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = PrepareScene(),
            locationPathName = "Build/Linux/AmbulanceSimulator",
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.None
        });
        Debug.Log("BUILD LINUX: " + report.summary.result);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    public static void BuildWebGL()
    {
        ConfigurePlayer();
        Directory.CreateDirectory("Build/WebGL");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = PrepareScene(),
            locationPathName = "Build/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        Debug.Log("BUILD WEBGL: " + report.summary.result);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
