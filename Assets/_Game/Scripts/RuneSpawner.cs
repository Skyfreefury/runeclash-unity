using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Hace aparecer runas en puntos fijos del mapa cada 20 s, hasta 12 a la vez (ERS RF-20).
/// Cada punto tiene como mucho una runa. También suelta las runas de los héroes que mueren.
/// Solo actúa en el servidor y durante la partida.
public class RuneSpawner : MonoBehaviour
{
    /// El del mapa activo; lo elige MapDefinition.
    public static RuneSpawner Instance { get; set; }

    [SerializeField] Rune runePrefab;
    [SerializeField] Transform[] points;
    [SerializeField] float interval = 20f;
    [SerializeField] int maxOnMap = 12;

    readonly Dictionary<Transform, Rune> occupied = new();
    float timer;

    static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    void Update()
    {
        var match = MatchManager.Instance;
        if (!IsServer || match == null || !match.Playing || Instance != this) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;
        SpawnWave();
    }

    /// Al empezar una partida: quita las runas que quedasen y la primera tanda sale al momento.
    public void ResetForMatch()
    {
        foreach (var r in new List<Rune>(Rune.All)) r.Collect();
        occupied.Clear();
        timer = 0f;
    }

    void SpawnWave()
    {
        int free = maxOnMap - Rune.All.Count;
        var shuffled = new List<Transform>(points);
        for (int i = 0; i < shuffled.Count && free > 0; i++)
        {
            int j = Random.Range(i, shuffled.Count);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            var p = shuffled[i];
            if (occupied.TryGetValue(p, out var r) && r != null) continue;
            // Con los carriles norte y sur cerrados (2v2 y 3v3) no salen runas en ellos.
            if (p.name.StartsWith("RunePointLane") && MapDefinition.Active != null && MapDefinition.Active.LanesClosed) continue;
            var rune = Spawn(p.position);
            rune.Spawner = this;
            occupied[p] = rune;
            free--;
        }
    }

    public void Release(Rune rune)
    {
        foreach (var kv in occupied)
            if (kv.Value == rune) { occupied.Remove(kv.Key); return; }
    }

    /// Runas que salen despedidas en círculo desde donde cayó un héroe.
    public void Drop(Vector2 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i / (float)count + Random.value * 0.2f) * Mathf.PI * 2f;
            Spawn(at).Burst(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 5f));
        }
    }

    Rune Spawn(Vector2 at)
    {
        var rune = Instantiate(runePrefab, at, Quaternion.identity);
        rune.GetComponent<NetworkObject>().Spawn(true);
        return rune;
    }
}
