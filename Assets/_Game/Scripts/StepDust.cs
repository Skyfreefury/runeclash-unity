using System.Collections.Generic;
using UnityEngine;

/// Nubecilla de polvo en cada pisada (solo visual, en cada equipo por su cuenta).
/// Sale del pie, crece, sube un poco y se desvanece en 0,35 s. Se reutilizan de una reserva.
public class StepDust : MonoBehaviour
{
    const float Life = 0.35f;
    static readonly Stack<StepDust> Pool = new();
    static Sprite sprite;

    SpriteRenderer sr;
    float age;
    Vector3 start;
    float drift;

    public static void Spawn(Vector3 feet, float side)
    {
        StepDust d;
        if (Pool.Count > 0) d = Pool.Pop();
        else
        {
            var go = new GameObject("StepDust");
            d = go.AddComponent<StepDust>();
            d.sr = go.AddComponent<SpriteRenderer>();
            d.sr.sprite = DustSprite();
            d.sr.sortingOrder = 9;
        }
        d.gameObject.SetActive(true);
        d.start = feet + new Vector3(side * 0.12f, 0f, 0f);
        d.drift = side;
        d.age = 0f;
        d.Apply();
    }

    /// Nube de 5x3 píxeles en tonos claros, a 16 píxeles por unidad.
    static Sprite DustSprite()
    {
        if (sprite != null) return sprite;
        var tex = new Texture2D(5, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var c = new Color(0.86f, 0.82f, 0.76f, 0.8f);
        var clear = new Color(0f, 0f, 0f, 0f);
        string[] rows = { ".##..", "#####", ".###." };
        for (int y = 0; y < 3; y++)
        for (int x = 0; x < 5; x++)
            tex.SetPixel(x, 2 - y, rows[y][x] == '#' ? c : clear);
        tex.Apply();
        sprite = Sprite.Create(tex, new Rect(0, 0, 5, 3), new Vector2(0.5f, 0f), 16f);
        return sprite;
    }

    void Apply()
    {
        float t = age / Life;
        transform.position = start + new Vector3(-drift * 0.15f * t, 0.12f * t, 0f);
        transform.localScale = Vector3.one * (0.7f + 0.6f * t);
        sr.color = new Color(1f, 1f, 1f, 0.75f * (1f - t));
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life)
        {
            gameObject.SetActive(false);
            Pool.Push(this);
            return;
        }
        Apply();
    }
}
