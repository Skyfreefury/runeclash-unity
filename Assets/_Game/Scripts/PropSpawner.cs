using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Cajas, cofres y cofre central de un mapa (ERS RF-21, RF-24, RF-26). Al empezar la partida el servidor
/// los crea en sus puntos como objetos de red. Las cajas rotas reaparecen a los 45 s.
/// También suelta esquirlas, orbes y runas en abanico.
public class PropSpawner : MonoBehaviour
{
    /// El del mapa activo; lo elige MapDefinition.
    public static PropSpawner Instance { get; set; }

    [SerializeField] Crate cratePrefab;
    [Tooltip("Barril explosivo: sale en lugar de una caja con esta probabilidad.")]
    [SerializeField] Crate barrelPrefab;
    [SerializeField, Range(0f, 1f)] float barrelChance = 0.25f;
    [SerializeField] Chest chestPrefab;
    [SerializeField] Chest centralChestPrefab;
    [SerializeField] Pickup shardPrefab;
    [SerializeField] Pickup healthOrbPrefab;
    [SerializeField] Pickup energyOrbPrefab;
    [SerializeField] Transform[] cratePoints;
    [SerializeField] Transform[] chestPoints;
    [SerializeField] Transform centralPoint;
    [SerializeField] float crateRespawn = 45f;

    readonly List<NetworkObject> spawned = new();
    readonly List<(int point, float at)> pending = new();

    public Transform CentralPoint => centralPoint;

    static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    public void ResetForMatch()
    {
        Clear();
        if (!IsServer) return;
        for (int i = 0; i < cratePoints.Length; i++) SpawnCrate(i);
        foreach (var p in chestPoints) SpawnChest(chestPrefab, p.position);
        if (centralPoint != null && centralChestPrefab != null) SpawnChest(centralChestPrefab, centralPoint.position);
    }

    public void Clear()
    {
        foreach (var n in spawned) if (n != null && n.IsSpawned) n.Despawn();
        spawned.Clear();
        pending.Clear();
        foreach (var p in new List<Pickup>(Pickup.All)) p.Collect();
    }

    void Update()
    {
        var match = MatchManager.Instance;
        if (!IsServer || match == null || !match.Playing || Instance != this) return;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (Time.time < pending[i].at) continue;
            int point = pending[i].point;
            // No reaparece encima de un héroe.
            bool blocked = false;
            foreach (var h in HeroController.All)
                if (Vector2.Distance(h.transform.position, cratePoints[point].position) < 1f) blocked = true;
            if (blocked) continue;
            pending.RemoveAt(i);
            SpawnCrate(point);
        }
    }

    void SpawnCrate(int point)
    {
        var prefab = barrelPrefab != null && Random.value < barrelChance ? barrelPrefab : cratePrefab;
        var crate = Instantiate(prefab, cratePoints[point].position, Quaternion.identity);
        crate.Spawner = this;
        crate.PointIndex = point;
        crate.NetworkObject.Spawn(true);
        spawned.Add(crate.NetworkObject);
    }

    void SpawnChest(Chest prefab, Vector2 at)
    {
        var chest = Instantiate(prefab, at, Quaternion.identity);
        chest.Spawner = this;
        chest.NetworkObject.Spawn(true);
        spawned.Add(chest.NetworkObject);
    }

    /// Caja rota: 1 o 2 esquirlas y, a veces, un orbe de vida o de energía.
    public void CrateBroken(Crate crate, HeroController breaker)
    {
        pending.Add((crate.PointIndex, Time.time + crateRespawn));
        spawned.Remove(crate.NetworkObject);
        Vector2 at = crate.transform.position;
        Drop(shardPrefab, at, Random.value < 0.5f ? 1 : 2);
        float r = Random.value;
        if (r < 0.25f) Drop(healthOrbPrefab, at, 1);
        else if (r < 0.55f) Drop(energyOrbPrefab, at, 1);
    }

    public void DropLoot(Vector2 at, int runes, int shards, int orbs)
    {
        if (RuneSpawner.Instance != null && runes > 0) RuneSpawner.Instance.Drop(at, runes);
        Drop(shardPrefab, at, shards);
        for (int i = 0; i < orbs; i++) Drop(Random.value < 0.5f ? healthOrbPrefab : energyOrbPrefab, at, 1);
    }

    void Drop(Pickup prefab, Vector2 at, int count)
    {
        if (prefab == null) return;
        for (int i = 0; i < count; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var p = Instantiate(prefab, at, Quaternion.identity);
            p.GetComponent<NetworkObject>().Spawn(true);
            p.Burst(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2.5f, 4.5f));
        }
    }
}
