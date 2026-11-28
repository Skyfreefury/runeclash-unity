using UnityEngine;

/// Efecto corto (chispa de impacto) que encoge y desaparece solo.
public class TimedEffect : MonoBehaviour
{
    [SerializeField] float lifetime = 0.12f;

    float age;
    Vector3 startScale;

    void Awake() => startScale = transform.localScale;

    void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime) { Destroy(gameObject); return; }
        transform.localScale = startScale * (1f - age / lifetime * 0.6f);
    }
}
