using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum PickupKind
{
    /// Llena la barra de nivel (ERS RF-21, RF-22).
    Esquirla,
    /// 2 de vida (RF-25).
    OrbeVida,
    /// 20 de energía (RF-25).
    OrbeEnergia,
}

/// Objeto del suelo que sale de cajas y cofres. Objeto de red: lo crea, mueve y recoge el servidor.
/// Sale despedido al aparecer y no se puede coger durante medio segundo.
public class Pickup : MonoBehaviour
{
    public static readonly List<Pickup> All = new();

    [SerializeField] PickupKind kind;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] float pickupDelay = 0.5f;
    [SerializeField] float lifetime = 40f;

    public PickupKind Kind => kind;

    Vector2 velocity;
    float age;
    float phase;
    bool collected;

    public bool CanBePicked => !collected && age >= pickupDelay;

    void OnEnable() => All.Add(this);
    void OnDisable()
    {
        All.Remove(this);
        var local = HeroController.Local;
        if (local != null && local.IsAlive && Vector2.Distance(local.transform.position, transform.position) < 1.6f)
            Sfx.Play(kind == PickupKind.Esquirla ? "shard" : "orb", 0.8f);
    }
    void Awake() => phase = Random.value * 10f;

    public void Burst(Vector2 initialVelocity) => velocity = initialVelocity;

    public void Collect()
    {
        if (collected) return;
        collected = true;
        var net = GetComponent<NetworkObject>();
        if (net != null && net.IsSpawned) net.Despawn();
        else Destroy(gameObject);
    }

    void Update()
    {
        age += Time.deltaTime;
        bool server = NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer;
        if (server && age >= lifetime) { Collect(); return; }
        if (server && velocity.sqrMagnitude > 0.0001f)
        {
            Vector2 next = (Vector2)transform.position + velocity * Time.deltaTime;
            if (GridNav.Instance == null || GridNav.Instance.IsWalkable(next)) transform.position = next;
            else velocity = Vector2.zero;
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, 12f * Time.deltaTime);
        }
        float y = Mathf.Round(Mathf.Sin((Time.time + phase) * 5f) * 1.5f) / 16f;
        sprite.transform.localPosition = new Vector3(0f, y, 0f);
    }
}
