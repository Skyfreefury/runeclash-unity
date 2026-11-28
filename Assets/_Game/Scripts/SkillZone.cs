using Unity.Netcode;
using UnityEngine;

/// Zona en el suelo que dura unos segundos (Consagración de la Paladina, nube de la Calavera de plaga).
/// Cada intervalo cura a los aliados y daña o envenena a los rivales que estén dentro. Solo calcula el servidor;
/// es un objeto de red para que todos la vean.
public class SkillZone : NetworkBehaviour
{
    [SerializeField] float radius = 2.5f;
    [SerializeField] float duration = 3f;
    [SerializeField] float interval = 1f;
    [SerializeField] int healAllies = 1;
    [SerializeField] int damageEnemies = 1;
    [SerializeField] int poisonDamage;
    [SerializeField] float poisonSeconds = 2f;
    [SerializeField] SpriteRenderer visual;

    HeroController owner;
    int team = -1;
    float age;
    float timer;

    public float Radius => radius;

    /// Servidor: crea la zona para el equipo del héroe.
    public static SkillZone SpawnServer(SkillZone prefab, Vector2 at, HeroController owner)
    {
        if (prefab == null || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return null;
        var zone = Instantiate(prefab, at, Quaternion.identity);
        zone.owner = owner;
        zone.team = owner != null ? owner.Team : -1;
        zone.NetworkObject.Spawn(true);
        return zone;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (visual != null)
        {
            // Late suave y se apaga al final.
            float a = Mathf.Clamp01((duration - age) / 0.4f) * (0.55f + Mathf.Sin(age * 8f) * 0.1f);
            var c = visual.color;
            visual.color = new Color(c.r, c.g, c.b, a);
        }
        if (!IsServer) return;
        if (age >= duration)
        {
            NetworkObject.Despawn();
            return;
        }
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;
        Pulse();
    }

    void Pulse()
    {
        foreach (var h in HeroController.All)
        {
            if (!h.IsAlive || Vector2.Distance(h.transform.position, transform.position) > radius) continue;
            bool ally = h.Team == team;
            if (ally)
            {
                if (healAllies > 0) h.Health.Heal(healAllies);
                continue;
            }
            var hit = new HitPayload { Damage = damageEnemies, PoisonDamage = poisonDamage, PoisonSeconds = poisonSeconds };
            Combat.Hit(h.GetComponent<Collider2D>(), hit, (h.transform.position - transform.position).normalized, owner);
        }
    }
}
