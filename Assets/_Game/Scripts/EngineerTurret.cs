using Unity.Netcode;
using UnityEngine;

/// Torreta del Ingeniero: dispara al rival visible más cercano durante 8 s.
/// El servidor dispara de verdad y los clientes ven una copia de cada bala.
public class EngineerTurret : NetworkBehaviour
{
    [SerializeField] Bullet bullet;
    [SerializeField] float range = 9f;
    [SerializeField] float interval = 0.6f;
    [SerializeField] float bulletSpeed = 14f;
    [SerializeField] int damage = 1;
    [SerializeField] float lifetime = 8f;
    [SerializeField] Transform head;

    HeroController owner;
    Collider2D own;
    float timer;
    float age;

    public static void SpawnServer(EngineerTurret prefab, Vector2 at, HeroController owner, float seconds)
    {
        var t = Instantiate(prefab, at, Quaternion.identity);
        t.owner = owner;
        t.lifetime = seconds;
        t.NetworkObject.Spawn(true);
    }

    void Awake() => own = GetComponent<Collider2D>();

    void Update()
    {
        if (!IsServer) return;
        age += Time.deltaTime;
        if (age >= lifetime || owner == null)
        {
            NetworkObject.Despawn();
            return;
        }
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector2 pos = transform.position;
        HeroController target = null;
        float best = range;
        foreach (var h in HeroController.All)
        {
            if (!owner.IsEnemy(h) || !h.IsAlive || h.IsHidden) continue;
            float d = Vector2.Distance(pos, h.transform.position);
            if (d < best && (GridNav.Instance == null || GridNav.Instance.HasLineOfSight(pos, h.transform.position))) { best = d; target = h; }
        }
        if (target == null) return;
        timer = interval;
        Vector2 dir = ((Vector2)target.transform.position - pos).normalized;
        Fire(dir, true);
        FireRpc(dir);
    }

    void Fire(Vector2 dir, bool real)
    {
        if (head != null) head.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        var shot = Instantiate(bullet, (Vector2)transform.position + dir * 0.5f, Quaternion.identity);
        shot.Launch(dir * bulletSpeed, new BulletSpec { Hit = HitPayload.Plain(damage) }, own, owner, !real);
    }

    [Rpc(SendTo.NotServer)]
    void FireRpc(Vector2 dir) => Fire(dir, false);
}
