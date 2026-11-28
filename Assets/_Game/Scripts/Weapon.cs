using System;
using System.Collections.Generic;
using UnityEngine;

/// Arma en la mano del héroe. Lee un WeaponData y ataca con proyectiles o con un tajo en arco.
public class Weapon : MonoBehaviour
{
    const float SwingDegrees = 70f;
    const float SwingTime = 0.12f;

    [SerializeField] SpriteRenderer sprite;
    [SerializeField] Transform muzzle;
    [SerializeField] SpriteRenderer flash;
    [SerializeField] float flashTime = 0.04f;
    [SerializeField] int bodySortingOrder = 10;

    public WeaponData Data { get; private set; }

    /// Se lanza en cada ataque con la intensidad de temblor de cámara del arma.
    public event Action<float> Attacked;

    float cooldown;
    int shotCount;
    float kick;
    float flashTimer;
    float angle;
    float swing;
    float restSide = 1f;
    float startSide = 1f;
    Vector2 aimDir = Vector2.right;
    readonly HashSet<IDamageable> struck = new();

    void Awake() => flash.enabled = false;

    public void Equip(WeaponData data)
    {
        Data = data;
        sprite.sprite = data != null ? data.sprite : null;
        float half = data != null && data.sprite != null ? data.sprite.bounds.extents.x : 0.3f;
        float hold = data != null ? data.holdDistance : 0.4f;
        sprite.transform.localPosition = new Vector3(hold, 0f, 0f);
        muzzle.localPosition = new Vector3(hold + half, 0.06f, 0f);
        swing = 0f;
        cooldown = 0.15f;
    }

    public void Aim(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        aimDir = direction.normalized;
        angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        sprite.flipY = aimDir.x < 0f;
        // Apuntando hacia arriba el arma queda detrás del cuerpo.
        sprite.sortingOrder = aimDir.y > 0.35f ? bodySortingOrder - 1 : bodySortingOrder + 1;
    }

    /// Ataque real (en el servidor): gasta energía, hace daño y devuelve el ángulo usado
    /// y si salió el proyectil especial, para que los clientes repitan el efecto con PlayRemote.
    public bool TryAttack(Collider2D owner, Energy energy, HeroController attacker, out float usedAngle, out bool special)
    {
        usedAngle = angle;
        special = false;
        if (Data == null || cooldown > 0f) return false;
        if (Data.energyCost > 0 && (energy == null || !energy.TrySpend(Data.energyCost))) return false;

        cooldown = 1f / Data.attacksPerSecond;
        if (Data.melee)
        {
            Swing(owner, attacker, angle, true);
        }
        else
        {
            int count = Mathf.Max(1, Data.projectileCount);
            usedAngle = count == 1 ? angle + UnityEngine.Random.Range(-Data.spreadDegrees, Data.spreadDegrees) : angle;
            special = Data.special == WeaponSpecial.CadaNDisparos && Data.specialProjectile != null
                      && (shotCount + 1) % Mathf.Max(1, Data.specialEvery) == 0;
            Shoot(owner, attacker, usedAngle, special, true);
        }
        Attacked?.Invoke(Data.shake);
        return true;
    }

    /// Copia visual de un ataque hecho en el servidor: mismas balas y tajos, sin daño.
    public void PlayRemote(Collider2D owner, float usedAngle, bool special)
    {
        if (Data == null) return;
        if (Data.melee) Swing(owner, null, usedAngle, false);
        else Shoot(owner, null, usedAngle, special, false);
        Attacked?.Invoke(Data.shake);
    }

    void Shoot(Collider2D owner, HeroController attacker, float baseAngle, bool special, bool real)
    {
        int count = Mathf.Max(1, Data.projectileCount);
        for (int i = 0; i < count; i++)
        {
            float offset = count > 1 ? Mathf.Lerp(-Data.spreadDegrees, Data.spreadDegrees, i / (count - 1f)) : 0f;
            float shot = (baseAngle + offset) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(shot), Mathf.Sin(shot));
            // Legendaria: cada N disparos sale el proyectil especial en lugar del primero normal.
            bool isSpecial = special && i == 0;
            Bullet prefab = isSpecial ? Data.specialProjectile : Data.projectile;
            float speed = isSpecial ? Data.specialSpeed : Data.projectileSpeed;
            Bullet bullet = Instantiate(prefab, muzzle.position, Quaternion.Euler(0f, 0f, baseAngle + offset));
            if (real) bullet.Launch(dir * speed, isSpecial ? Data.specialDamage : Data.damage, owner, attacker);
            else bullet.LaunchCosmetic(dir * speed, owner);
        }
        shotCount++;
        kick = 1f;
        flashTimer = flashTime;
        flash.enabled = true;
    }

    /// Golpea una vez a cada objetivo dentro del alcance y del arco, delante de la mira.
    void Swing(Collider2D owner, HeroController attacker, float swingAngle, bool real)
    {
        startSide = restSide;
        restSide = -restSide;
        swing = 1f;

        Vector2 origin = transform.position;
        float rad = swingAngle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        if (real)
        {
            struck.Clear();
            foreach (Collider2D col in Physics2D.OverlapCircleAll(origin, Data.meleeRange))
            {
                if (col == owner || col.isTrigger) continue;
                if (!col.TryGetComponent(out IDamageable target) || !struck.Add(target)) continue;
                if (attacker != null && col.TryGetComponent(out HeroController other) && other.Team == attacker.Team) continue;
                Vector2 to = col.ClosestPoint(origin) - origin;
                if (to.sqrMagnitude > 0.0001f && Vector2.Angle(dir, to) > Data.meleeArcDegrees * 0.5f) continue;
                target.TakeHit(Data.damage, dir, attacker);
            }
        }

        if (Data.slashEffect != null)
            Instantiate(Data.slashEffect, origin + dir * Data.meleeRange * 0.55f, Quaternion.Euler(0f, 0f, swingAngle));

        // Legendaria: la onda de luz sale del tajo y atraviesa.
        if (Data.special == WeaponSpecial.OndaDeLuz && Data.specialProjectile != null)
        {
            var wave = Instantiate(Data.specialProjectile, origin + dir * 0.5f, Quaternion.Euler(0f, 0f, swingAngle));
            if (real) wave.Launch(dir * Data.specialSpeed, Data.specialDamage, owner, attacker);
            else wave.LaunchCosmetic(dir * Data.specialSpeed, owner);
        }
    }

    void Update()
    {
        cooldown -= Time.deltaTime;
        kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 12f);
        swing = Mathf.MoveTowards(swing, 0f, Time.deltaTime / SwingTime);

        float swingOffset = 0f;
        if (Data != null && Data.melee)
            swingOffset = Mathf.Lerp(restSide, startSide, swing) * SwingDegrees * (sprite.flipY ? -1f : 1f);
        transform.rotation = Quaternion.Euler(0f, 0f, angle + swingOffset);

        if (Data != null && !Data.melee)
            sprite.transform.localPosition = new Vector3(Data.holdDistance - kick * Data.recoil, 0f, 0f);

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f) flash.enabled = false;
        }
    }
}
