using Unity.Netcode;
using UnityEngine;

public enum TotemKind
{
    Curacion,
    Rayos,
}

/// Tótem de la Chamana. Curación: cura 1 a ella y a los aliados cercanos cada intervalo.
/// Rayos: lanza un rayo de 1 al rival visible más cercano; cada rayo cura 1 a la Chamana (pasiva Ecos).
/// No recibe daño. Lo crea y lo gobierna el servidor.
public class Totem : NetworkBehaviour
{
    [SerializeField] TotemKind kind;
    [SerializeField] float radius = 3f;
    [SerializeField] float interval = 1f;
    [SerializeField] int amount = 1;
    [SerializeField] GameObject pulseEffect;

    HeroController owner;
    float lifetime = 8f;
    float age;
    float timer;

    public static void SpawnServer(Totem prefab, Vector2 at, HeroController owner, float seconds)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
        var t = Instantiate(prefab, at, Quaternion.identity);
        t.owner = owner;
        t.lifetime = seconds;
        t.timer = 0.3f;
        t.NetworkObject.Spawn(true);
    }

    void Update()
    {
        if (!IsServer) return;
        age += Time.deltaTime;
        if (age >= lifetime || owner == null || !owner.IsSpawned)
        {
            NetworkObject.Despawn();
            return;
        }
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;
        Vector2 pos = transform.position;
        if (kind == TotemKind.Curacion)
        {
            bool any = false;
            foreach (var h in HeroController.All)
            {
                if ((h != owner && h.Team != owner.Team) || !h.IsAlive || Vector2.Distance(pos, h.transform.position) > radius) continue;
                if (h.Health.Current >= h.Health.MaxHealth) continue;
                h.Health.Heal(amount);
                any = true;
            }
            if (any)
            {
                HeroController.CountUse("TotemCura");
                Pulse(pos);
                PulseRpc(pos);
            }
            return;
        }
        HeroController target = null;
        float best = radius;
        foreach (var h in HeroController.All)
        {
            if (!owner.IsEnemy(h) || !h.IsAlive || h.IsHidden) continue;
            float d = Vector2.Distance(pos, h.transform.position);
            if (d < best && (GridNav.Instance == null || GridNav.Instance.HasLineOfSight(pos, h.transform.position))) { best = d; target = h; }
        }
        if (target == null) return;
        HeroController.CountUse("TotemRayo");
        Vector2 dir = ((Vector2)target.transform.position - pos).normalized;
        if (Combat.Hit(target.GetComponent<Collider2D>(), HitPayload.Plain(amount), dir, owner) && owner.IsAlive) owner.Health.Heal(1);
        Pulse(target.transform.position);
        PulseRpc(target.transform.position);
    }

    void Pulse(Vector2 at)
    {
        if (pulseEffect != null) Instantiate(pulseEffect, at, Quaternion.identity);
        Sfx.Play(kind == TotemKind.Rayos ? "hit" : "rune", at, 0.4f);
    }

    [Rpc(SendTo.NotServer)]
    void PulseRpc(Vector2 at) => Pulse(at);
}
