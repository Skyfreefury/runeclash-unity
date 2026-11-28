using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

/// Instala paquetes desde modo batch (Unity elige la versión compatible con el editor).
/// Uso: -executeMethod PackageInstaller.InstallNetcode, sin -quit: sale solo al terminar.
public static class PackageInstaller
{
    static AddAndRemoveRequest request;

    public static void InstallNetcode()
    {
        request = Client.AddAndRemove(new[] { "com.unity.netcode.gameobjects" });
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (request == null || !request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Success)
        {
            foreach (var p in request.Result)
                if (p.name.Contains("netcode") || p.name.Contains("transport"))
                    Debug.Log($"[PackageInstaller] {p.name} {p.version}");
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError($"[PackageInstaller] Error: {request.Error?.message}");
            EditorApplication.Exit(1);
        }
    }
}
