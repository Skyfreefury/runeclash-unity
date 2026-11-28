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
        netHits.Value -= 1;
        if (netHits.Value > 0) return;
        if (Spawner != null) Spawner.CrateBroken(this, attacker);
        NetworkObject.Despawn();
    }

    void Update()
    {
        if (netHits.Value != lastHits) { lastHits = netHits.Value; flash = 0.1f; Sfx.Play("hit", transform.position, 0.4f); }
        flash -= Time.deltaTime;
        if (sprite == null) return;
        sprite.color = flash > 0f ? new Color(1f, 0.7f, 0.7f) : Color.white;
        if (crackedSprite != null && netHits.Value == 1) sprite.sprite = crackedSprite;
    }
}
