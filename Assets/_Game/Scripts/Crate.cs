using Unity.Netcode;
using UnityEngine;

/// Caja destructible (ERS RF-21, RF-34): bloquea el paso y las balas hasta romperse.
/// Al romperse suelta esquirlas y a veces un orbe. Reaparece en su sitio a los 45 s (PropSpawner).
public class Crate : NetworkBehaviour, IDamageable
{
    [SerializeField] int hits = 3;
    [SerializeField] SpriteRenderer sprite;
    /// Se pone cuando le queda un golpe.
    [SerializeField] Sprite crackedSprite;
    [SerializeField] Color tint = Color.white;
    [Header("Barril explosivo")]
    [SerializeField] bool explosive;
    [SerializeField] float blastRadius = 1.8f;
    [SerializeField] int blastDamage = 4;
    [SerializeField] GameObject blastEffect;

    public static readonly System.Collections.Generic.List<Crate> All = new();

    readonly NetworkVariable<int> netHits = new();

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
    int lastHits;
    float flash;

    public PropSpawner Spawner { get; set; }
    public int PointIndex { get; set; }

    public override void OnNetworkSpawn()
    {
        if (IsServer) netHits.Value = hits;
        lastHits = netHits.Value;
    }

    public void TakeHit(int damage, Vector2 direction, HeroController attacker)
    {
        if (!IsServer || damage <= 0 || netHits.Value <= 0) return;
        // Un golpe fuerte (explosión, meteoro) revienta un barril de una vez: así estallan en cadena.
        netHits.Value -= explosive && damage >= 3 ? netHits.Value : 1;
        if (netHits.Value > 0) return;
        if (explosive)
        {
            BlastRpc();
            // La baja cuenta para quien rompió el barril; no daña a su equipo.
            Bullet.Area(transform.position, blastRadius, HitPayload.Plain(blastDamage), attacker);
        }
        if (Spawner != null) Spawner.CrateBroken(this, attacker);
        NetworkObject.Despawn();
    }

    public bool Explosive => explosive;

    [Rpc(SendTo.Everyone)]
    void BlastRpc()
    {
        if (blastEffect != null) Instantiate(blastEffect, transform.position, Quaternion.identity);
        Sfx.Play("explosion", transform.position, 1f);
        // Tiembla la pantalla si el héroe propio está cerca.
        var local = HeroController.Local;
        if (Camera.main != null && local != null && Vector2.Distance(local.transform.position, transform.position) < 6f
            && Camera.main.TryGetComponent(out CameraFollow follow)) follow.Shake(0.25f);
    }

    void Update()
    {
        if (netHits.Value != lastHits) { lastHits = netHits.Value; flash = 0.1f; Sfx.Play("hit", transform.position, 0.4f); }
        flash -= Time.deltaTime;
        if (sprite == null) return;
        // El barril late cuando le queda un golpe.
        Color baseColor = explosive && netHits.Value == 1 ? Color.Lerp(tint, Color.white, Mathf.PingPong(Time.time * 4f, 1f)) : tint;
        sprite.color = flash > 0f ? new Color(1f, 0.7f, 0.7f) : baseColor;
        if (crackedSprite != null && netHits.Value == 1) sprite.sprite = crackedSprite;
    }
}
