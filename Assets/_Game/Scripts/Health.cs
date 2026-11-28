using System;
using UnityEngine;

/// Vida y escudo (ERS RF-14). El escudo absorbe el daño primero y se recarga solo
/// de 1 en 1 tras unos segundos sin recibir daño. La vida solo sube con curas.
/// En red solo el servidor calcula; los clientes reciben los valores con ApplyRemote.
public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] int maxHealth = 6;
    [SerializeField] int maxShield = 4;
    [SerializeField] float shieldDelay = 3f;
    [SerializeField] float shieldRegenInterval = 0.5f;

    /// Escala del retraso de recarga del escudo (aura de la Paladina: 0,5).
    public float ShieldDelayScale { get; set; } = 1f;
    public int MaxHealth => maxHealth;
    public int MaxShield => maxShield;
    public int Current { get; private set; }
    public int Shield { get; private set; }
    public bool IsDead { get; private set; }
    public bool Invulnerable => remote ? remoteInvulnerable : invulnerableTimer > 0f || immuneTimer > 0f;

    /// Devuelve true si un impacto que viaja en esa dirección, de ese atacante, queda bloqueado
    /// (Muralla de escudo, Parada del Samurái).
    public Func<Vector2, HeroController, bool> Blocks;

    public event Action<int> Damaged;
    public event Action Blocked;
    /// Se lanza al morir con el héroe que dio el golpe final (null si no fue un héroe).
    public event Action<HeroController> Died;

    public HeroController LastAttacker { get; private set; }

    float invulnerableTimer;
    float immuneTimer;
    float sinceDamage;
    float regenTimer;
    bool remote;
    bool remoteInvulnerable;

    void Awake() => ResetFull();

    public void Configure(int health, int shield)
    {
        maxHealth = health;
        maxShield = shield;
        ResetFull();
    }

    /// Cambia los máximos sin rellenar (mejoras de vida y escudo). Lo ganado se suma al actual.
    public void SetMax(int health, int shield)
    {
        Current = Mathf.Clamp(Current + Mathf.Max(0, health - maxHealth), 0, health);
        Shield = Mathf.Clamp(Shield + Mathf.Max(0, shield - maxShield), 0, Mathf.Max(shield, Shield));
        maxHealth = health;
        maxShield = shield;
    }

    /// Escudo por encima del máximo (Égida). Se pierde con el daño y no se recarga.
    public void AddOvershield(int amount)
    {
        if (!IsDead) Shield = Mathf.Min(Shield + amount, maxShield + amount);
    }

    public void ResetFull()
    {
        Current = maxHealth;
        Shield = maxShield;
        IsDead = false;
        LastAttacker = null;
        sinceDamage = shieldDelay;
    }

    /// En un cliente: muestra los valores que manda el servidor y no calcula nada.
    public void ApplyRemote(int current, int shield, bool dead, bool invulnerable)
    {
        remote = true;
        Current = current;
        Shield = shield;
        IsDead = dead;
        remoteInvulnerable = invulnerable;
    }

    public void SetInvulnerable(float seconds) => invulnerableTimer = seconds;
    public void ClearInvulnerable() => invulnerableTimer = 0f;

    /// Bendición de la Paladina: inmune a los golpes; no se pierde al atacar.
    public void SetImmune(float seconds) => immuneTimer = Mathf.Max(immuneTimer, seconds);

    public void Heal(int amount)
    {
        if (!IsDead) Current = Mathf.Min(maxHealth, Current + amount);
    }

    public void TakeHit(int damage, Vector2 direction, HeroController attacker)
    {
        if (remote || IsDead || Invulnerable || damage <= 0) return;
        if (Blocks != null && Blocks(direction, attacker))
        {
            Blocked?.Invoke();
            return;
        }

        sinceDamage = 0f;
        if (attacker != null) LastAttacker = attacker;
        int absorbed = Mathf.Min(Shield, damage);
        Shield -= absorbed;
        Current -= damage - absorbed;
        Damaged?.Invoke(damage);

        if (Current <= 0)
        {
            Current = 0;
            IsDead = true;
            Died?.Invoke(LastAttacker);
        }
    }

    void Update()
    {
        if (remote) return;
        invulnerableTimer -= Time.deltaTime;
        immuneTimer -= Time.deltaTime;
        if (IsDead) return;

        sinceDamage += Time.deltaTime;
        if (sinceDamage >= shieldDelay * ShieldDelayScale && Shield < maxShield)
        {
            regenTimer += Time.deltaTime;
            if (regenTimer >= shieldRegenInterval)
            {
                regenTimer = 0f;
                Shield++;
            }
        }
        else
        {
            regenTimer = 0f;
        }
    }
}
