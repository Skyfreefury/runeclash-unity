using UnityEngine;

/// Torreta de prácticas: dispara balas lentas al héroe si está a tiro.
/// Sirve para probar escudo, vida, bloqueo y muerte sin otro jugador.
public class PracticeTurret : MonoBehaviour
{
    [SerializeField] Bullet bullet;
    [SerializeField] float interval = 1.4f;
    [SerializeField] float range = 9f;
    [SerializeField] float bulletSpeed = 7f;
    [SerializeField] int damage = 1;

    Health target;
    Collider2D own;
    float timer;

    void Start()
    {
        var hero = FindFirstObjectByType<HeroController>();
        if (hero != null) target = hero.GetComponent<Health>();
        own = GetComponent<Collider2D>();
        timer = interval;
    }

    void Update()
    {
        if (target == null || target.IsDead) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector2 to = target.transform.position - transform.position;
        if (to.magnitude > range) return;
        timer = interval;
        Vector2 dir = to.normalized;
        var shot = Instantiate(bullet, (Vector2)transform.position + dir * 0.6f, Quaternion.identity);
        shot.Launch(dir * bulletSpeed, damage, own, null);
    }
}
