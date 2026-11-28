using UnityEngine;

/// Lo que lleva un golpe además del daño: estados y curas (docs/CLASES.md, sección 5).
public struct HitPayload
{
    public int Damage;
    public int PoisonDamage;
    public float PoisonSeconds;
    public float StunSeconds;
    /// Si es false no se aplican multiplicadores del atacante (rebotes de veneno, zonas).
    public bool Scaled;

    public static HitPayload Plain(int damage) => new() { Damage = damage, Scaled = false };

    public static HitPayload From(WeaponData w, int damage) => new()
    {
        Damage = damage,
        PoisonDamage = w != null ? w.poisonDamage : 0,
        PoisonSeconds = w != null ? w.poisonSeconds : 0f,
        StunSeconds = w != null ? w.stunSeconds : 0f,
        Scaled = true,
    };
}

/// Cálculo de daño en el servidor. Todo golpe de héroe pasa por aquí: mejoras de daño,
/// golpe desde las sombras (x2), puñalada por la espalda (+50%), veneno y aturdimiento.
public static class Combat
{
    /// Aplica un golpe. Devuelve true si el objetivo era golpeable (no aliado).
    public static bool Hit(Collider2D col, HitPayload hit, Vector2 direction, HeroController attacker)
    {
        if (col == null || !col.TryGetComponent(out IDamageable target)) return false;
        HeroController victim = col.GetComponent<HeroController>();
        if (attacker != null && victim != null && (victim == attacker || victim.Team == attacker.Team)) return false;

        float damage = hit.Damage;
        if (hit.Scaled && attacker != null)
        {
            damage *= attacker.Upgrades.DamageScale;
            if (attacker.ConsumeStealthStrike()) damage *= 2f;
            // Pasiva de la Pícara: el golpe llega por detrás si va en el mismo sentido en que mira la víctima.
            if (victim != null && attacker.Class != null && attacker.Class.skill == ClassSkill.Sombra
                && direction.sqrMagnitude > 0.01f && Vector2.Dot(victim.AimDir, direction.normalized) > 0.5f)
                damage *= 1.5f;
        }
        target.TakeHit(RoundRandom(damage), direction, attacker);
        if (victim != null && attacker != null) attacker.OnHitDealt();
        // Pasiva de la Cazadora (Rastro).
        if (victim != null && attacker != null && attacker.Class != null && attacker.Class.skill == ClassSkill.Cepo) victim.MarkTracked(3f);

        // Hoja envenenada de la Pícara: sus siguientes golpes envenenan.
        if (hit.Scaled && victim != null && attacker != null && attacker.ConsumePoisonCharge())
        {
            hit.PoisonDamage += 3;
            hit.PoisonSeconds = Mathf.Max(hit.PoisonSeconds, 3f);
        }
        if (victim != null && victim.Status != null && !victim.Health.Invulnerable)
        {
            if (hit.PoisonDamage > 0) victim.Status.Poison(hit.PoisonDamage, hit.PoisonSeconds, attacker);
            if (hit.StunSeconds > 0f) victim.Status.Stun(hit.StunSeconds);
        }
        return true;
    }

    /// 2,4 de daño hace 2 el 60% de las veces y 3 el 40%: las mejoras de +20% cuentan también con daños pequeños.
    public static int RoundRandom(float value)
    {
        int whole = Mathf.FloorToInt(value);
        return whole + (Random.value < value - whole ? 1 : 0);
    }

    /// Rival más cercano a un punto dentro del radio, sin contar a los de 'skip'.
    public static HeroController NearestEnemy(Vector2 at, float radius, HeroController attacker, System.Collections.Generic.ICollection<HeroController> skip = null)
    {
        HeroController best = null;
        float bestDist = radius;
        foreach (var h in HeroController.All)
        {
            if (!h.IsAlive || (skip != null && skip.Contains(h))) continue;
            if (attacker != null && (h == attacker || h.Team == attacker.Team)) continue;
            float d = Vector2.Distance(at, h.transform.position);
            if (d < bestDist) { bestDist = d; best = h; }
        }
        return best;
    }
}
