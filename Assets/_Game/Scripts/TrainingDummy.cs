using UnityEngine;

/// Muñeco de prácticas con vida. Se tiñe y tiembla al recibir daño, cae a 0 y reaparece a los 3 s.
[RequireComponent(typeof(Health))]
public class TrainingDummy : MonoBehaviour
{
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] int maxHealth = 10;
    [SerializeField] float respawnDelay = 3f;
    [SerializeField] float flashTime = 0.08f;

    public Health Health { get; private set; }
    public int TotalDamage { get; private set; }
    public int Deaths { get; private set; }

    Collider2D col;
    float respawnTimer;
    float flash;
    float wobble;
    float wobbleSign = 1f;

    void Awake()
    {
        Health = GetComponent<Health>();
        col = GetComponent<Collider2D>();
        Health.Configure(maxHealth, 0);
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;
    }

    void OnDamaged(int damage)
    {
        TotalDamage += damage;
        flash = flashTime;
        wobble = 1f;
        wobbleSign = -wobbleSign;
    }

    void OnDied(HeroController killer)
    {
        Deaths++;
        sprite.enabled = false;
        col.enabled = false;
        respawnTimer = respawnDelay;
    }

    void Update()
    {
        if (Health.IsDead)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer > 0f) return;
            Health.ResetFull();
            sprite.enabled = true;
            col.enabled = true;
        }

        flash -= Time.deltaTime;
        sprite.color = flash > 0f ? new Color(1f, 0.45f, 0.45f) : Color.white;
        wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 5f);
        float x = Mathf.Sin(Time.time * 45f) * wobble * 0.125f * wobbleSign;
        sprite.transform.localPosition = new Vector3(x, 0f, 0f);
    }
}
