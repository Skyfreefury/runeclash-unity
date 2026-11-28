using Unity.Netcode;
using UnityEngine;

/// Cofre (ERS RF-24): se abre al tocarlo, suelta runas, esquirlas y un orbe, y se rellena a los 60 s.
/// El cofre del centro (RF-26) está cerrado hasta la mitad de la partida; entonces se abre solo
/// y suelta 10 runas y 5 esquirlas. La interfaz lo anuncia 10 s antes.
public class Chest : NetworkBehaviour
{
    [SerializeField] bool central;
    [SerializeField] float refill = 60f;
    [SerializeField] float openRadius = 0.9f;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] Sprite closedSprite;
    [SerializeField] Sprite openSprite;

    public static readonly System.Collections.Generic.List<Chest> All = new();

    readonly NetworkVariable<bool> netOpen = new();

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
    float refillTimer;
    bool centralDone;

    public override void OnNetworkSpawn()
    {
        netOpen.OnValueChanged += (_, open) =>
        {
            if (!open) return;
            Sfx.Play("chest", transform.position);
            if (central) Sfx.Play("explosion", transform.position, 0.6f);
        };
    }

    public bool Central => central;
    public bool IsOpen => netOpen.Value;
    public PropSpawner Spawner { get; set; }

    void Update()
    {
        if (sprite != null) sprite.sprite = netOpen.Value ? openSprite : closedSprite;
        var match = MatchManager.Instance;
        if (!IsServer || match == null || !match.Playing) return;

        if (central)
        {
            if (!centralDone && match.Elapsed >= match.Duration * 0.5f)
            {
                centralDone = true;
                netOpen.Value = true;
                Spawner.DropLoot(transform.position, 10, 5, 2);
            }
            return;
        }

        if (netOpen.Value)
        {
            refillTimer -= Time.deltaTime;
            if (refillTimer <= 0f) netOpen.Value = false;
            return;
        }
        foreach (var h in HeroController.All)
        {
            if (!h.IsAlive || Vector2.Distance(h.transform.position, transform.position) > openRadius) continue;
            netOpen.Value = true;
            refillTimer = refill;
            Spawner.DropLoot(transform.position, 2, 2, 1);
            return;
        }
    }
}
