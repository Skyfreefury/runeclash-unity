using UnityEngine;

/// Efecto corto que desaparece solo. Con fotogramas los reproduce a lo largo de su vida y se desvanece
/// en el último 30 %; sin fotogramas encoge hasta el 40 %.
public class TimedEffect : MonoBehaviour
{
    [SerializeField] float lifetime = 0.12f;
    [SerializeField] Sprite[] frames;

    float age;
    Vector3 startScale;
    SpriteRenderer sr;

    void Awake()
    {
        startScale = transform.localScale;
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime) { Destroy(gameObject); return; }
        float t = age / lifetime;
        if (frames != null && frames.Length > 0 && sr != null)
        {
            sr.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(t * frames.Length))];
            var c = sr.color;
            c.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            sr.color = c;
            return;
        }
        transform.localScale = startScale * (1f - t * 0.6f);
    }
}
