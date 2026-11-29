using System.Collections.Generic;
using UnityEngine;

/// Efectos de sonido (F8). Los clips salen de Tools/sfx_gen.py y viven en Resources/Audio.
/// Cada ordenador los toca por su cuenta cuando ve el efecto, así no viajan por la red.
/// Los sonidos con posición bajan de volumen con la distancia a la cámara.
public static class Sfx
{
    const int Voices = 20;
    const float Hearing = 18f;

    static readonly Dictionary<string, AudioClip> Clips = new();
    static readonly Dictionary<string, float> LastPlayed = new();
    static AudioSource[] pool;
    static int next;

    /// Volumen general de 0 a 1 (ERS RF-07). Se guarda en las preferencias.
    public static float Volume
    {
        get => PlayerPrefs.GetFloat("volume", 0.8f);
        set
        {
            PlayerPrefs.SetFloat("volume", Mathf.Clamp01(value));
            AudioListener.volume = Muted ? 0f : Mathf.Clamp01(value);
        }
    }

    /// Las pruebas automáticas (-autotest) y -mute arrancan el juego sin sonido.
    public static readonly bool Muted = System.Array.Exists(System.Environment.GetCommandLineArgs(),
        a => a == "-autotest" || a == "-mute");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        AudioListener.volume = Muted ? 0f : Volume;
        var go = new GameObject("Sfx");
        Object.DontDestroyOnLoad(go);
        pool = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            pool[i] = go.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].spatialBlend = 0f;
        }
    }

    public static void Play(string name, float volume = 1f, float pitchVariation = 0.08f) => Play(name, null, volume, pitchVariation);

    public static void Play(string name, Vector2? at, float volume = 1f, float pitchVariation = 0.08f)
    {
        if (pool == null || Application.isBatchMode) return;
        if (at.HasValue && Camera.main != null)
        {
            float d = Vector2.Distance(at.Value, Camera.main.transform.position);
            volume *= Mathf.Clamp01(1f - d / Hearing);
        }
        if (volume < 0.03f) return;
        // Muchos impactos en el mismo fotograma suenan como uno.
        if (LastPlayed.TryGetValue(name, out float last) && Time.unscaledTime - last < 0.03f) return;
        LastPlayed[name] = Time.unscaledTime;

        if (!Clips.TryGetValue(name, out var clip))
        {
            clip = Resources.Load<AudioClip>($"Audio/{name}");
            Clips[name] = clip;
        }
        if (clip == null) return;
        var src = pool[next];
        next = (next + 1) % pool.Length;
        src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        src.PlayOneShot(clip, volume);
    }

    /// Sonido del ataque según el arma.
    public static string ForWeapon(WeaponData w)
    {
        if (w == null) return null;
        if (w.melee) return "slash";
        if (w.chargeTime > 0f || (w.projectile != null && w.projectile.name.StartsWith("Flecha"))) return "bow";
        return w.energyCost >= 2 ? "magic" : "shot";
    }
}

/// Números de daño que flotan sobre los héroes. Cada ordenador los saca de los cambios de vida y escudo.
public static class DamageNumbers
{
    public struct Entry
    {
        public Vector2 Position;
        public int Amount;
        public float Born;
        public bool Heal;
        public bool OnLocal;
    }

    public static readonly List<Entry> Live = new();

    public static void Add(Vector2 at, int amount, bool heal, bool onLocal)
    {
        if (amount == 0) return;
        Live.Add(new Entry { Position = at + new Vector2(Random.Range(-0.2f, 0.2f), 0.9f), Amount = amount, Born = Time.time, Heal = heal, OnLocal = onLocal });
        if (Live.Count > 60) Live.RemoveAt(0);
    }
}
