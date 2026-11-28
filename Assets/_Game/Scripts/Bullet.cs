using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Algo que recibe daño: héroes, muñecos y cajas. El atacante puede ser null (torreta de prácticas).
public interface IDamageable
{
    void TakeHit(int damage, Vector2 direction, HeroController attacker);
}

/// Cómo se comporta una bala concreta: daño, estados y efectos del arma y de las mejoras.
public struct BulletSpec
{
    public HitPayload Hit;
    public int Pierce;
    public int Bounces;
    public int Chain;
    public float ChainRange;
    public float HomingDegrees;
    public int HealAllies;
    public SkillZone ZoneOnHit;
    /// Disparo letal de la Cazadora: mata con la mitad de vida o menos; si no, deja al rival con 1 y sin escudo.
    public bool Lethal;

    public static BulletSpec Simple(int damage) => new() { Hit = HitPayload.Plain(damage) };
}

/// Bala que avanza con un rayo por fotograma, así no atraviesa muros finos a alta velocidad.
/// Atraviesa a los compañeros de equipo del que dispara (ERS RF-18), salvo si los cura.
/// Puede atravesar rivales, rebotar en muros, saltar a otro rival (cadena), perseguir y dejar una zona.
/// En los clientes vuela una copia sin daño (cosmetic) para que se vea igual.
public class Bullet : MonoBehaviour
{
    /// Balas en vuelo en este ordenador, para que los tajos las puedan desviar.
    public static readonly List<Bullet> Live = new();

    [SerializeField] float lifetime = 1.5f;
    [SerializeField] GameObject hitEffect;
    [Tooltip("Atraviesa a todos los objetivos y solo se para en muros (Onda de luz).")]
    [SerializeField] bool pierce;
    [Tooltip("Si es mayor que 0, explota al chocar y daña a todos los rivales en ese radio (Meteoro).")]
    [SerializeField] float explosionRadius;
    [SerializeField] int explosionDamage = 4;
    [SerializeField] GameObject explosionEffect;
    [Tooltip("Quemadura (veneno) que deja la explosión en cada rival (Bola de fuego).")]
    [SerializeField] int explosionPoison;

    Vector2 velocity;
    BulletSpec spec;
    Collider2D owner;
    HeroController attacker;
    float age;
    bool cosmetic;
    readonly HashSet<IDamageable> pierced = new();
    readonly HashSet<HeroController> chained = new();

    public void Launch(Vector2 initialVelocity, int hitDamage, Collider2D shooter, HeroController shooterHero) =>
        Launch(initialVelocity, BulletSpec.Simple(hitDamage), shooter, shooterHero, false);

    /// cosmetic = true en los clientes: vuela, choca y salta la chispa, pero el daño lo pone el servidor.
    public void Launch(Vector2 initialVelocity, BulletSpec bulletSpec, Collider2D shooter, HeroController shooterHero, bool isCosmetic)
    {
        velocity = initialVelocity;
        spec = bulletSpec;
        owner = shooter;
        attacker = shooterHero;
        cosmetic = isCosmetic;
        Face();
    }

    public HeroController Attacker => attacker;

    void OnEnable() => Live.Add(this);
    void OnDisable() => Live.Remove(this);

    /// Un tajo rival la destruye en el aire.
    public void Deflect()
    {
        if (hitEffect != null) Instantiate(hitEffect, transform.position, Quaternion.identity);
        Sfx.Play("deflect", transform.position, 0.8f);
        Destroy(gameObject);
    }

    public void LaunchCosmetic(Vector2 initialVelocity, Collider2D shooter) =>
        Launch(initialVelocity, default, shooter, null, true);

    void Face() => transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);

    void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            // El meteoro explota también al llegar a su alcance máximo.
            if (explosionRadius > 0f) Explode(transform.position);
            Destroy(gameObject);
            return;
        }

        if (spec.HomingDegrees > 0f) Steer();

        Vector2 pos = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(pos, step.normalized, step.magnitude))
        {
            if (hit.collider == owner || hit.collider.isTrigger) continue;
            var hero = hit.collider.GetComponent<HeroController>();
            // Esquivando: las balas le atraviesan.
            if (hero != null && hero.Dodging) continue;
            // Muralla de escudo del Caballero: la bala vuelve hacia quien la lanzó y pasa a ser suya.
            if (hero != null && attacker != null && hero.Team != attacker.Team && hero.ReflectsFrom(velocity.normalized))
            {
                Reflect(hit.point, hero);
                return;
            }
            if (attacker != null && hero != null && (hero == attacker || hero.Team == attacker.Team))
            {
                if (spec.HealAllies <= 0 || hero == attacker || !hero.IsAlive) continue;
                if (!cosmetic) hero.Health.Heal(spec.HealAllies);
                End(hit.point, false);
                return;
            }

            bool damageable = hit.collider.TryGetComponent(out IDamageable target);
            if (damageable && (pierce || spec.Pierce > 0))
            {
                if (pierced.Add(target))
                {
                    if (!cosmetic) Combat.Hit(hit.collider, spec.Hit, velocity.normalized, attacker);
                    if (hero != null) chained.Add(hero);
                    if (hitEffect != null) Instantiate(hitEffect, hit.point, Quaternion.identity);
                    if (!pierce) spec.Pierce--;
                }
                continue;
            }

            if (!damageable && spec.Bounces > 0)
            {
                spec.Bounces--;
                velocity = Vector2.Reflect(velocity, hit.normal);
                transform.position = hit.point + hit.normal * 0.05f;
                Face();
                return;
            }

            if (damageable && !cosmetic) Combat.Hit(hit.collider, LethalHit(hero), velocity.normalized, attacker);
            if (hero != null && spec.Chain > 0) ChainFrom(hit.point, hero);
            End(hit.point, true);
            return;
        }
        transform.position = pos + step;
    }

    /// Golpe del disparo letal según la vida del rival; el resto de balas usa su golpe normal.
    HitPayload LethalHit(HeroController hero)
    {
        if (!spec.Lethal || hero == null) return spec.Hit;
        HeroController.CountUse("DisparoLetalImpacto");
        var h = hero.Health;
        int total = h.Current + h.Shield;
        int damage = h.Current * 2 <= h.MaxHealth ? total : Mathf.Max(1, total - 1);
        return new HitPayload { Damage = damage, Scaled = false };
    }

    void Reflect(Vector2 at, HeroController knight)
    {
        Vector2 dir = attacker != null && attacker.IsAlive
            ? ((Vector2)attacker.transform.position - at).normalized
            : -velocity.normalized;
        velocity = dir * velocity.magnitude;
        if (!cosmetic) HeroController.CountUse("BalaDevuelta");
        attacker = knight;
        owner = knight.GetComponent<Collider2D>();
        pierced.Clear();
        chained.Clear();
        age = 0f;
        spec.Lethal = false;
        transform.position = at + dir * 0.4f;
        Face();
        if (hitEffect != null) Instantiate(hitEffect, at, Quaternion.identity);
        Sfx.Play("deflect", at, 0.9f);
    }

    void End(Vector2 at, bool impact)
    {
        if (hitEffect != null) Instantiate(hitEffect, at, Quaternion.identity);
        if (impact) Sfx.Play("hit", at, 0.5f);
        if (impact && explosionRadius > 0f) Explode(at);
        if (impact && spec.ZoneOnHit != null && !cosmetic) SkillZone.SpawnServer(spec.ZoneOnHit, at, attacker);
        Destroy(gameObject);
    }

    /// Rayo en cadena: sale una bala nueva desde el impacto hacia el rival más cercano que aún no tocó.
    void ChainFrom(Vector2 at, HeroController hitHero)
    {
        chained.Add(hitHero);
        var next = Combat.NearestEnemy(at, spec.ChainRange, attacker, chained);
        if (next == null) return;
        Vector2 dir = ((Vector2)next.transform.position - at).normalized;
        var copy = Instantiate(this, at + dir * 0.3f, Quaternion.identity);
        var nextSpec = spec;
        nextSpec.Chain--;
        copy.chained.UnionWith(chained);
        copy.Launch(dir * velocity.magnitude, nextSpec, hitHero.GetComponent<Collider2D>(), attacker, cosmetic);
    }

    /// Persigue al rival más cercano (Grimorio del Vacío).
    void Steer()
    {
        var target = Combat.NearestEnemy(transform.position, 7f, attacker);
        if (target == null) return;
        Vector2 want = (Vector2)target.transform.position - (Vector2)transform.position;
        float current = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        float goal = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
        float angle = Mathf.MoveTowardsAngle(current, goal, spec.HomingDegrees * Time.deltaTime) * Mathf.Deg2Rad;
        velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * velocity.magnitude;
        Face();
    }

    /// Daño en área a todos los rivales del que disparó, nunca a él ni a su equipo.
    void Explode(Vector2 at)
    {
        if (explosionEffect != null) Instantiate(explosionEffect, at, Quaternion.identity);
        Sfx.Play("explosion", at, 0.9f);
        if (cosmetic) return;
        var hit = HitPayload.From(null, explosionDamage);
        hit.PoisonDamage = explosionPoison;
        hit.PoisonSeconds = 2f;
        Area(at, explosionRadius, hit, attacker);
    }

    /// Golpe en área de servidor: cada objetivo una vez. Lo usan el meteoro y el Martillo del Ocaso.
    public static void Area(Vector2 at, float radius, HitPayload hit, HeroController attacker)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer) return;
        var done = new HashSet<IDamageable>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(at, radius))
        {
            if (col.isTrigger || !col.TryGetComponent(out IDamageable target) || !done.Add(target)) continue;
            Vector2 dir = ((Vector2)col.transform.position - at).normalized;
            Combat.Hit(col, hit, dir, attacker);
        }
    }
}
