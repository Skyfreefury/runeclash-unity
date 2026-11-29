using System;
using System.Collections.Generic;
using UnityEngine;

/// Arma en la mano del héroe. Lee un WeaponData y ataca con proyectiles o con un tajo en arco.
/// Las armas con carga (arcos) cargan mientras se mantiene pulsado y disparan al soltar o al máximo.
/// Las mejoras del héroe (Mods) cambian cadencia, rebotes, atravesar y disparo doble.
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
    /// Mejoras del héroe; las pone HeroController en todos los ordenadores.
    public UpgradeSet Mods { get; set; }
    /// Sobrecarga del Ingeniero: multiplica la cadencia mientras dura.
    public float RateBoost { get; set; } = 1f;
    /// Carga actual de 0 a 1 (arcos), para la interfaz.
    public float Charge01 => Data != null && Data.chargeTime > 0f ? Mathf.Clamp01(chargeTime / Data.chargeTime) : 0f;

    /// Se lanza en cada ataque con la intensidad de temblor de cámara del arma.
    public event Action<float> Attacked;

    float cooldown;
    int shotCount;
    int hitCount;
    float kick;
    float flashTimer;
    float angle;
    float swing;
    float restSide = 1f;
    float startSide = 1f;
    float chargeTime;
    bool charging;
    Vector2 aimDir = Vector2.right;
    readonly HashSet<IDamageable> struck = new();

    SpriteRenderer offhand;

    void Awake() => SetFlash(false);

    /// El fogonazo lleva una luz en el mismo objeto: se apaga el objeto entero, no solo el sprite,
    /// o la luz se queda encendida y delata al héroe (Sombra de la Pícara).
    void SetFlash(bool on)
    {
        if (flash.gameObject.activeSelf != on) flash.gameObject.SetActive(on);
    }

    public void Equip(WeaponData data)
    {
        Data = data;
        sprite.sprite = data != null ? data.sprite : null;
        float half = data != null && data.sprite != null ? data.sprite.bounds.extents.x : 0.3f;
        float hold = data != null ? data.holdDistance : 0.4f;
        sprite.transform.localPosition = new Vector3(hold, 0f, 0f);
        // Segunda arma: copia del sprite principal, en la mano de atrás y un poco más corta de agarre.
        if (data != null && data.offhandSprite != null)
        {
            if (offhand == null)
            {
                offhand = new GameObject("Offhand").AddComponent<SpriteRenderer>();
                offhand.transform.SetParent(transform, false);
                offhand.sharedMaterial = sprite.sharedMaterial;
                offhand.sortingLayerID = sprite.sortingLayerID;
            }
            offhand.sprite = data.offhandSprite;
            offhand.gameObject.SetActive(true);
        }
        else if (offhand != null) offhand.gameObject.SetActive(false);
        muzzle.localPosition = new Vector3(hold + half, 0.06f, 0f);
        swing = 0f;
        cooldown = 0.15f;
        charging = false;
        chargeTime = 0f;
    }

    /// Oculta el arma (Sombra de la Pícara vista por un rival).
    public void SetHidden(bool hidden)
    {
        sprite.enabled = !hidden;
        if (offhand != null) offhand.enabled = !hidden;
        if (hidden) SetFlash(false);
    }

    public void Aim(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        aimDir = direction.normalized;
        angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        sprite.flipY = aimDir.x < 0f;
        // Apuntando hacia arriba el arma queda detrás del cuerpo.
        sprite.sortingOrder = aimDir.y > 0.35f ? bodySortingOrder - 1 : bodySortingOrder + 1;
        if (offhand != null)
        {
            // La mano de atrás queda al otro lado del cuerpo: detrás salvo apuntando hacia abajo.
            offhand.flipY = sprite.flipY;
            offhand.sortingOrder = aimDir.y < -0.35f ? bodySortingOrder + 1 : bodySortingOrder - 1;
        }
    }

    /// Ataque real (en el servidor), se llama cada fotograma con el botón. Gasta energía, hace daño
    /// y devuelve el ángulo, si salió el proyectil especial y el daño, para que los clientes repitan el efecto.
    public bool TryAttack(bool held, Collider2D owner, Energy energy, HeroController attacker, out float usedAngle, out bool special, out int damage)
    {
        usedAngle = angle;
        special = false;
        damage = Data != null ? Data.damage : 0;
        if (Data == null || cooldown > 0f) { charging = false; chargeTime = 0f; return false; }

        if (Data.chargeTime > 0f)
        {
            if (held)
            {
                charging = true;
                chargeTime += Time.deltaTime;
                if (chargeTime < Data.chargeTime) return false;
            }
            else if (!charging) return false;
            float t = Mathf.Clamp01(chargeTime / Data.chargeTime);
            damage = Mathf.RoundToInt(Mathf.Lerp(Data.chargeMinDamage, Data.damage, t));
            charging = false;
            chargeTime = 0f;
        }
        else if (!held) return false;

        if (Data.energyCost > 0 && (energy == null || !energy.TrySpend(Data.energyCost))) return false;

        cooldown = 1f / (Data.attacksPerSecond * Mods.RateScale * RateBoost);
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
            Shoot(owner, attacker, usedAngle, special, damage, true);
        }
        Sfx.Play(Sfx.ForWeapon(Data), transform.position, 0.7f);
        Attacked?.Invoke(Data.shake);
        return true;
    }

    /// Copia visual de un ataque hecho en el servidor: mismas balas y tajos, sin daño.
    public void PlayRemote(Collider2D owner, HeroController attacker, float usedAngle, bool special, int damage)
    {
        if (Data == null) return;
        if (Data.melee) Swing(owner, attacker, usedAngle, false);
        else Shoot(owner, attacker, usedAngle, special, damage, false);
        Sfx.Play(Sfx.ForWeapon(Data), transform.position, 0.7f);
        Attacked?.Invoke(Data.shake);
    }

    BulletSpec MakeSpec(int damage) => new()
    {
        Hit = HitPayload.From(Data, damage),
        Pierce = Data.pierceCount + Mods.Pierce,
        Bounces = Data.wallBounces + Mods.Bounces,
        Chain = Data.chainCount,
        ChainRange = Data.chainRange,
        HomingDegrees = Data.homingDegrees,
        HealAllies = Data.healAllies,
        ZoneOnHit = Data.zoneOnHit,
    };

    void Shoot(Collider2D owner, HeroController attacker, float baseAngle, bool special, int damage, bool real)
    {
        int count = Mathf.Max(1, Data.projectileCount);
        // Mejora de disparo doble: una bala más por cada bala, algo desviada, con la mitad de daño.
        int copies = 1 + Mods.ExtraShots;
        for (int c = 0; c < copies; c++)
        {
            float copyOffset = c == 0 ? 0f : (c % 2 == 1 ? 6f : -6f) * ((c + 1) / 2);
            int copyDamage = c == 0 ? damage : Mathf.Max(1, damage / 2);
            for (int i = 0; i < count; i++)
            {
                float offset = copyOffset + (count > 1 ? Mathf.Lerp(-Data.spreadDegrees, Data.spreadDegrees, i / (count - 1f)) : 0f);
                float shot = (baseAngle + offset) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(shot), Mathf.Sin(shot));
                // Legendaria: cada N disparos sale el proyectil especial en lugar del primero normal.
                bool isSpecial = special && i == 0 && c == 0;
                Bullet prefab = isSpecial ? Data.specialProjectile : Data.projectile;
                if (prefab == null) continue;
                float speed = isSpecial ? Data.specialSpeed : Data.projectileSpeed;
                var spec = MakeSpec(isSpecial ? Data.specialDamage : copyDamage);
                Bullet bullet = Instantiate(prefab, muzzle.position, Quaternion.Euler(0f, 0f, baseAngle + offset));
                bullet.Launch(dir * speed, spec, owner, attacker, !real);
            }
        }
        shotCount++;
        kick = 1f;
        flashTimer = flashTime;
        SetFlash(true);
    }

    /// Golpea una vez a cada objetivo dentro del alcance y del arco, delante de la mira.
    /// Cura a los aliados del arco si el arma cura (Incensario).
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
            bool hitSomeone = false;
            foreach (Collider2D col in Physics2D.OverlapCircleAll(origin, Data.meleeRange))
            {
                if (col == owner || col.isTrigger) continue;
                if (!col.TryGetComponent(out IDamageable target) || !struck.Add(target)) continue;
                Vector2 to = col.ClosestPoint(origin) - origin;
                if (to.sqrMagnitude > 0.0001f && Vector2.Angle(dir, to) > Data.meleeArcDegrees * 0.5f) continue;
                if (attacker != null && col.TryGetComponent(out HeroController other) && other.Team == attacker.Team)
                {
                    if (Data.healAllies > 0 && other != attacker) other.Health.Heal(Data.healAllies);
                    continue;
                }
                if (Combat.Hit(col, HitPayload.From(Data, Data.damage), dir, attacker)) hitSomeone = true;
            }
            if (hitSomeone && Data.healEveryHits > 0 && attacker != null && ++hitCount % Data.healEveryHits == 0)
                attacker.Health.Heal(1);
        }

        // Los tajos destruyen las balas rivales que pasan por su arco (en todos los ordenadores).
        if (attacker != null)
        {
            foreach (var b in Bullet.Live.ToArray())
            {
                if (b == null || b.Attacker == null || b.Attacker.Team == attacker.Team) continue;
                Vector2 to = (Vector2)b.transform.position - origin;
                if (to.magnitude > Data.meleeRange + 0.3f || Vector2.Angle(dir, to) > Data.meleeArcDegrees * 0.5f) continue;
                b.Deflect();
            }
        }

        if (Data.slashEffect != null)
            Instantiate(Data.slashEffect, origin + dir * Data.meleeRange * 0.55f, Quaternion.Euler(0f, 0f, swingAngle));

        // Legendaria: la onda de luz sale del tajo y atraviesa.
        if (Data.special == WeaponSpecial.OndaDeLuz && Data.specialProjectile != null)
        {
            var wave = Instantiate(Data.specialProjectile, origin + dir * 0.5f, Quaternion.Euler(0f, 0f, swingAngle));
            wave.Launch(dir * Data.specialSpeed, new BulletSpec { Hit = HitPayload.From(null, Data.specialDamage) }, owner, attacker, !real);
        }

        // Legendaria: un rayo cae en la punta del golpe y daña en área.
        if (Data.special == WeaponSpecial.RayoAlGolpear)
        {
            Vector2 tip = origin + dir * Data.meleeRange * 0.8f;
            if (Data.specialEffect != null) Instantiate(Data.specialEffect, tip, Quaternion.identity);
            if (real) Bullet.Area(tip, Data.specialRadius, HitPayload.From(null, Data.specialDamage), attacker);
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
        if (offhand != null && offhand.gameObject.activeSelf && Data != null)
        {
            // Golpe cruzado: la segunda hoja barre al revés que la primera, 0,2 casillas al lado.
            float side = sprite.flipY ? 0.2f : -0.2f;
            offhand.transform.localPosition = new Vector3(Data.holdDistance - 0.08f, side, 0f);
            offhand.transform.localRotation = Quaternion.Euler(0f, 0f, -2f * swingOffset);
        }

        if (Data != null && !Data.melee)
            sprite.transform.localPosition = new Vector3(Data.holdDistance - kick * Data.recoil - Charge01 * 0.08f, 0f, 0f);

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f) SetFlash(false);
        }
    }
}
