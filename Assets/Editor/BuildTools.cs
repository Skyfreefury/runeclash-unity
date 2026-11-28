using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// Exporta la build de Windows a Builds/Windows/Runeclash.exe.
/// Menú Runeclash > Build Windows, o -executeMethod BuildTools.BuildWindows.
public static class BuildTools
{
    [MenuItem("Runeclash/Build Windows")]
    public static void BuildWindows()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Game/Scenes/Main.unity" },
            locationPathName = "Builds/Windows/Runeclash.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[BuildTools] {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errores");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
