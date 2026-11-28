using UnityEditor;
using UnityEngine;

/// Fase F0: carpetas y ajustes del reproductor. La escena la genera PrototypeSetup.
/// Se lanza desde el menú Runeclash > Preparar proyecto o en modo batch con
/// -executeMethod ProjectSetup.Run. Se puede repetir sin romper nada.
public static class ProjectSetup
{
    const string Root = "Assets/_Game";

    // Resolución interna 480x270 con casillas de 16 px. Escala entera x3 a 1440x810 y x4 a 1920x1080.
    const int RefWidth = 480;
    const int RefHeight = 270;

    [MenuItem("Runeclash/Preparar proyecto")]
    public static void Run()
    {
        CreateFolders();
        ConfigurePlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] Proyecto preparado.");
    }

    static void CreateFolders()
    {
        foreach (var sub in new[] { "Scripts", "Scenes", "Art", "Data", "Prefabs", "Audio" })
        {
            var path = $"{Root}/{sub}";
            if (!AssetDatabase.IsValidFolder(path))
            {
                if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "_Game");
                AssetDatabase.CreateFolder(Root, sub);
            }
        }
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.productName = "Runeclash";
        PlayerSettings.companyName = "Skyfreefury";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = RefWidth * 3;
        PlayerSettings.defaultScreenHeight = RefHeight * 3;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true; // necesario para probar varias instancias en red
    }
}
