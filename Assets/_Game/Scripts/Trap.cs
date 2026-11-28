using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Cepo de la Cazadora: trampa oculta que inmoviliza 1,5 s al primer rival que la pisa.
/// Como mucho 2 por cazadora: al poner la tercera se quita la más antigua.
/// Solo la ven la cazadora y su equipo.
public class Trap : NetworkBehaviour
{
    const int MaxPerOwner = 2;
    static readonly Dictionary<HeroController, List<Trap>> ByOwner = new();

    [SerializeField] float triggerRadius = 0.55f;
    [SerializeField] float rootSeconds = 1.5f;
    [SerializeField] float lifetime = 40f;
    [SerializeField] SpriteRenderer visual;

    readonly NetworkVariable<int> netTeam = new(-1);
    HeroController owner;
    float age;

    public static void SpawnServer(Trap prefab, Vector2 at, HeroController owner)
    {
        var trap = Instantiate(prefab, at, Quaternion.identity);
        trap.owner = owner;
        trap.netTeam.Value = owner.Team;
        trap.NetworkObject.Spawn(true);
        if (!ByOwner.TryGetValue(owner, out var list)) ByOwner[owner] = list = new List<Trap>();
        list.Add(trap);
        while (list.Count > MaxPerOwner)
        {
            var old = list[0];
            list.RemoveAt(0);
            if (old != null && old.IsSpawned) old.NetworkObject.Despawn();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (owner != null && ByOwner.TryGetValue(owner, out var list)) list.Remove(this);
    }

    void Update()
    {
        var local = HeroController.Local;
        if (visual != null) visual.enabled = local == null || local.Team == netTeam.Value;
        if (!IsServer) return;
        age += Time.deltaTime;
        if (age >= lifetime || owner == null)
        {
            NetworkObject.Despawn();
            return;
        }
        foreach (var h in HeroController.All)
        {
            if (!h.IsAlive || h.Team == netTeam.Value || h.Health.Invulnerable) continue;
            if (Vector2.Distance(h.transform.position, transform.position) > triggerRadius) continue;
            h.Status.Root(rootSeconds);
            Combat.Hit(h.GetComponent<Collider2D>(), HitPayload.Plain(1), Vector2.zero, owner);
            NetworkObject.Despawn();
            return;
        }
    }
}
