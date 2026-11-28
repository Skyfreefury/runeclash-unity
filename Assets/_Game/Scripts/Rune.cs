using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// Runa en el suelo (ERS RF-20). Vale 1 punto mientras se lleva encima.
/// Es un objeto de red: la crea, la mueve y la recoge solo el servidor.
/// Las que suelta un héroe al morir salen despedidas y no se pueden coger durante medio segundo.
public class Rune : MonoBehaviour
{
    public static readonly List<Rune> All = new();

    [SerializeField] SpriteRenderer sprite;
    [SerializeField] float pickupDelay = 0.5f;

    public RuneSpawner Spawner { get; set; }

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
        if (local != null && local.IsAlive && Vector2.Distance(local.transform.position, transform.position) < 1.6f) Sfx.Play("rune", 0.8f);
    }

    void Awake() => phase = Random.value * 10f;

    public void Burst(Vector2 initialVelocity) => velocity = initialVelocity;

    /// Servidor: la runa desaparece para todos.
    public void Collect()
    {
        if (collected) return;
        collected = true;
        if (Spawner != null) Spawner.Release(this);
        var net = GetComponent<NetworkObject>();
        if (net != null && net.IsSpawned) net.Despawn();
        else Destroy(gameObject);
    }

    void Update()
    {
        age += Time.deltaTime;
        bool server = NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer;
        if (server && velocity.sqrMagnitude > 0.0001f)
        {
            Vector2 next = (Vector2)transform.position + velocity * Time.deltaTime;
            // No atraviesa muros al salir despedida.
            if (GridNav.Instance == null || GridNav.Instance.IsWalkable(next)) transform.position = next;
            else velocity = Vector2.zero;
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, 12f * Time.deltaTime);
        }
        float y = Mathf.Round(Mathf.Sin((Time.time + phase) * 4f) * 1.5f) / 16f;
        sprite.transform.localPosition = new Vector3(0f, y, 0f);
    }
}
