using UnityEngine;

/// Estados alterados de un héroe, solo en el servidor: veneno, aturdido e inmovilizado.
/// Aturdido: no se mueve ni ataca. Inmovilizado (cepo): no se mueve pero ataca.
public class StatusEffects : MonoBehaviour
{
    Health health;
    int poisonLeft;
    float poisonInterval;
    float poisonTimer;
    HeroController poisoner;
    float stunLeft;
    float rootLeft;
    float slowLeft;
    float slowScale = 1f;

    public bool Poisoned => poisonLeft > 0;
    public HeroController Poisoner => poisoner;
    public bool Stunned => stunLeft > 0f;
    public bool Rooted => rootLeft > 0f;
    public bool CanMove => !Stunned && !Rooted;
    /// Maldición de la Bruja: multiplica la velocidad mientras dura.
    public float SlowScale => slowLeft > 0f ? slowScale : 1f;

    void Awake() => health = GetComponent<Health>();

    /// Veneno de 'damage' puntos repartidos en 'seconds'. Se acumula con el que queda, hasta 6 puntos.
    public void Poison(int damage, float seconds, HeroController from)
    {
        if (damage <= 0) return;
        poisonLeft = Mathf.Min(poisonLeft + damage, 6);
        poisonInterval = Mathf.Max(0.2f, seconds / damage);
        poisonTimer = poisonInterval;
        poisoner = from;
    }

    public void Stun(float seconds) => stunLeft = Mathf.Max(stunLeft, seconds);
    public void Root(float seconds) => rootLeft = Mathf.Max(rootLeft, seconds);

    public void Slow(float scale, float seconds)
    {
        slowScale = scale;
        slowLeft = Mathf.Max(slowLeft, seconds);
    }

    public void Clear()
    {
        poisonLeft = 0;
        poisoner = null;
        stunLeft = 0f;
        rootLeft = 0f;
        slowLeft = 0f;
    }

    void Update()
    {
        stunLeft -= Time.deltaTime;
        rootLeft -= Time.deltaTime;
        slowLeft -= Time.deltaTime;
        if (poisonLeft <= 0 || health == null || health.IsDead) return;
        poisonTimer -= Time.deltaTime;
        if (poisonTimer > 0f) return;
        poisonTimer = poisonInterval;
        poisonLeft--;
        // El veneno no rompe la invulnerabilidad ni se bloquea con escudo de frente: daño directo.
        health.TakeHit(1, Vector2.zero, poisoner);
    }
}
