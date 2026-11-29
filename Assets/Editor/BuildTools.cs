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
        ApplyAppIcon();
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

    /// Icono del .exe y de la barra de tareas: Art/UI/app_icon.png (prompt 42 de docs/ARTE.md).
    /// Si no existe, Unity deja su icono por defecto.
    static void ApplyAppIcon()
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/UI/app_icon.png");
        if (icon == null) { Debug.Log("[BuildTools] Sin app_icon.png: icono por defecto de Unity."); return; }
        var target = UnityEditor.Build.NamedBuildTarget.Unknown;
        int n = PlayerSettings.GetIcons(target, IconKind.Application).Length;
        var icons = new Texture2D[Mathf.Max(1, n)];
        for (int i = 0; i < icons.Length; i++) icons[i] = icon;
        PlayerSettings.SetIcons(target, icons, IconKind.Application);
        Debug.Log($"[BuildTools] Icono: {icon.width}x{icon.height}");
    }
}
