using UnityEngine;

/// Energía para armas mágicas y de fuego (ERS RF-15). Se recarga sola.
/// En red solo el servidor la gasta y recarga; los clientes la muestran con ApplyRemote.
public class Energy : MonoBehaviour
{
    [SerializeField] int max = 180;
    [SerializeField] float regenPerSecond = 2f;

    public int Max => max;
    public float Current { get; private set; }

    bool remote;

    void Awake() => Current = max;

    public void Configure(int maxEnergy, float regen)
    {
        max = maxEnergy;
        regenPerSecond = regen;
        Current = max;
    }

    public void ApplyRemote(float current)
    {
        remote = true;
        Current = current;
    }

    public void Refill() => Current = max;

    /// Cambia el máximo sin rellenar (mejora de +50% de energía).
    public void SetMax(int maxEnergy, float regen)
    {
        Current += Mathf.Max(0, maxEnergy - max);
        max = maxEnergy;
        regenPerSecond = regen;
        Current = Mathf.Min(Current, max);
    }

    public void Add(float amount)
    {
        if (!remote) Current = Mathf.Min(max, Current + amount);
    }

    public bool TrySpend(int amount)
    {
        if (remote || Current < amount) return false;
        Current -= amount;
        return true;
    }

    void Update()
    {
        if (!remote) Current = Mathf.Min(max, Current + regenPerSecond * Time.deltaTime);
    }
}
