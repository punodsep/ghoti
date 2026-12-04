using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// เมนู Tools/Build: บิลด์ APK (ติดตั้งลงมือถือได้) ไปที่ Builds/Ghoti.apk
public static class BuildTools
{
    [MenuItem("Tools/Build/Android APK")]
    public static void BuildAndroidApk()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Directory.CreateDirectory("Builds");

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "Builds/Ghoti.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log("[Build] APK " + report.summary.result + " size=" + (report.summary.totalSize / (1024 * 1024)) + "MB errors=" + report.summary.totalErrors);
    }
}
