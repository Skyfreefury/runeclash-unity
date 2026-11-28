using Unity.Netcode;
using UnityEngine;

/// Diablillo de la Bruja (habilidad E) y esqueleto del Nigromante: persigue al rival visible más cercano
/// y le muerde cada cierto tiempo durante unos segundos. No recibe daño. Lo mueve el servidor y
/// NetworkTransform lo reparte.
public class Imp : NetworkBehaviour
{
    /// Servidor: invocaciones vivas (la Explosión de cadáver del Nigromante busca aquí las suyas).
    public static readonly System.Collections.Generic.List<Imp> Alive = new();
    public HeroController Owner => owner;

    [SerializeField] float speed = 6f;
    [SerializeField] float sightRange = 8f;
    [SerializeField] float biteRange = 0.7f;
    [SerializeField] float biteInterval = 1f;
    [SerializeField] int damage = 1;
    [SerializeField] SpriteRenderer visual;
    [SerializeField] GameObject biteEffect;

    HeroController owner;
    float lifetime = 8f;
    float age;
    float biteTimer;
    float bob;
    Vector2 lastPos;

    public static void SpawnServer(Imp prefab, Vector2 at, HeroController owner, float seconds)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
        var imp = Instantiate(prefab, at, Quaternion.identity);
        imp.owner = owner;
        imp.lifetime = seconds;
        imp.biteTimer = 0.3f;
        imp.NetworkObject.Spawn(true);
        Alive.Add(imp);
    }

    public override void OnNetworkDespawn() => Alive.Remove(this);

    /// Servidor: hace desaparecer la invocación (Explosión de cadáver).
    public void Remove()
    {
        Alive.Remove(this);
        if (IsSpawned) NetworkObject.Despawn();
    }

    void Update()
    {
        // En todos los ordenadores: mira hacia donde va y da saltitos.
        Vector2 pos = transform.position;
        Vector2 moved = pos - lastPos;
        lastPos = pos;
        if (visual != null)
        {
            if (Mathf.Abs(moved.x) > 0.001f) visual.flipX = moved.x < 0f;
            bob += Time.deltaTime * 16f;
            visual.transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(bob)) * 0.1f, 0f);
        }
        if (!IsServer) return;

        age += Time.deltaTime;
        if (age >= lifetime || owner == null || !owner.IsSpawned)
        {
            NetworkObject.Despawn();
            return;
        }
        biteTimer -= Time.deltaTime;

        HeroController target = null;
        float best = sightRange;
        foreach (var h in HeroController.All)
        {
            if (!owner.IsEnemy(h) || !h.IsAlive || h.IsHidden) continue;
            float d = Vector2.Distance(pos, h.transform.position);
            if (d < best && (GridNav.Instance == null || GridNav.Instance.HasLineOfSight(pos, h.transform.position))) { best = d; target = h; }
        }

        // Sin rival a la vista vuelve junto a la Bruja.
        Vector2 goal = target != null ? (Vector2)target.transform.position : (Vector2)owner.transform.position + new Vector2(0.6f, 0.4f);
        Vector2 to = goal - pos;
        float stop = target != null ? biteRange * 0.8f : 1f;
        if (to.magnitude > stop)
        {
            Vector2 next = pos + to.normalized * speed * Time.deltaTime;
            if (GridNav.Instance == null || GridNav.Instance.IsWalkable(next)) transform.position = next;
        }
        if (target != null && best <= biteRange && biteTimer <= 0f)
        {
            biteTimer = biteInterval;
            HeroController.CountUse("MordiscoDiablillo");
            Combat.Hit(target.GetComponent<Collider2D>(), HitPayload.Plain(damage), to.normalized, owner);
            BiteFx(target.transform.position);
            BiteRpc(target.transform.position);
        }
    }

    void BiteFx(Vector2 at)
    {
        if (biteEffect != null) Instantiate(biteEffect, at, Quaternion.identity);
        Sfx.Play("hit", at, 0.4f);
    }

    [Rpc(SendTo.NotServer)]
    void BiteRpc(Vector2 at) => BiteFx(at);
}
