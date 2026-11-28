using System.Collections.Generic;
using UnityEngine;

/// Algo que recibe daño: héroes y muñecos. El atacante puede ser null (torreta de prácticas).
public interface IDamageable
{
    void TakeHit(int damage, Vector2 direction, HeroController attacker);
}

/// Bala que avanza con un rayo por fotograma, así no atraviesa muros finos a alta velocidad.
/// Atraviesa a los compañeros de equipo del que dispara (ERS RF-18).
public class Bullet : MonoBehaviour
{
    [SerializeField] float lifetime = 1.5f;
    [SerializeField] GameObject hitEffect;
    [Tooltip("Atraviesa a los objetivos y solo se para en muros (Onda de luz).")]
    [SerializeField] bool pierce;
    [Tooltip("Si es mayor que 0, explota al chocar y daña a todos los rivales en ese radio (Meteoro).")]
    [SerializeField] float explosionRadius;
    [SerializeField] int explosionDamage = 4;
    [SerializeField] GameObject explosionEffect;

    Vector2 velocity;
    int damage;
    Collider2D owner;
    HeroController attacker;
    float age;
    bool cosmetic;
    readonly HashSet<IDamageable> pierced = new();

    public void Launch(Vector2 initialVelocity, int hitDamage, Collider2D shooter, HeroController shooterHero)
    {
        velocity = initialVelocity;
        damage = hitDamage;
        owner = shooter;
        attacker = shooterHero;
    }

    /// Copia visual en un cliente: vuela, choca y salta la chispa, pero el daño lo pone el servidor.
    public void LaunchCosmetic(Vector2 initialVelocity, Collider2D shooter)
    {
        velocity = initialVelocity;
        owner = shooter;
        cosmetic = true;
    }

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

        Vector2 pos = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(pos, step.normalized, step.magnitude))
        {
            if (hit.collider == owner || hit.collider.isTrigger) continue;
            if (attacker != null && hit.collider.TryGetComponent(out HeroController other) && other.Team == attacker.Team) continue;
            bool damageable = hit.collider.TryGetComponent(out IDamageable target);
            if (cosmetic && damageable && pierce) continue;
            if (cosmetic) damageable = false;
            if (pierce && damageable)
            {
                if (pierced.Add(target)) target.TakeHit(damage, velocity.normalized, attacker);
                continue;
            }
            if (damageable) target.TakeHit(damage, velocity.normalized, attacker);
            if (hitEffect != null) Instantiate(hitEffect, hit.point, Quaternion.identity);
            if (explosionRadius > 0f) Explode(hit.point);
            Destroy(gameObject);
            return;
        }
        transform.position = pos + step;
    }

    /// Daño en área a todos los rivales del que disparó, nunca a él ni a su equipo.
    void Explode(Vector2 at)
    {
        if (explosionEffect != null) Instantiate(explosionEffect, at, Quaternion.identity);
        if (cosmetic) return;
        var done = new HashSet<IDamageable>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(at, explosionRadius))
        {
            if (col.isTrigger || !col.TryGetComponent(out IDamageable target) || !done.Add(target)) continue;
            if (attacker != null && col.TryGetComponent(out HeroController h) && (h == attacker || h.Team == attacker.Team)) continue;
            Vector2 dir = ((Vector2)col.transform.position - at).normalized;
            target.TakeHit(explosionDamage, dir, attacker);
        }
    }
}
