using UnityEngine;

/// Música de fondo (docs/MUSICA.md). Las pistas viven en Resources/Music y se eligen según lo que pasa:
/// menú y sala, combate en cada mapa y último minuto. Si una pista no existe se usa la del menú.
/// Cambia de pista con un fundido de 1,5 s y repite la pista al acabar.
public class MusicPlayer : MonoBehaviour
{
    const float Fade = 1.5f;

    /// Volumen de la música de 0 a 1, aparte del volumen general. Se guarda en las preferencias.
    public static float Volume
    {
        get => PlayerPrefs.GetFloat("music", 0.6f);
        set => PlayerPrefs.SetFloat("music", Mathf.Clamp01(value));
    }

    AudioSource a, b;
    string current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Application.isBatchMode) return;
        var go = new GameObject("Music");
        DontDestroyOnLoad(go);
        go.AddComponent<MusicPlayer>();
    }

    void Awake()
    {
        a = MakeSource();
        b = MakeSource();
    }

    AudioSource MakeSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        return s;
    }

    /// Pista que toca ahora mismo según el estado de la partida.
    static string Wanted()
    {
        var m = MatchManager.Instance;
        if (m == null || !m.Playing) return "musica_menu";
        if (m.Remaining <= 60f) return "musica_ultimo_minuto";
        return m.IsTeamMode ? "musica_fortaleza" : "musica_coliseo";
    }

    void Update()
    {
        string want = Wanted();
        var clip = Resources.Load<AudioClip>($"Music/{want}") ?? Resources.Load<AudioClip>("Music/musica_menu");
        if (clip != null && clip.name != current)
        {
            // La que suena pasa a 'b' y se apaga; la nueva entra por 'a'.
            (a, b) = (b, a);
            a.clip = clip;
            a.time = 0f;
            a.Play();
            current = clip.name;
        }
        float step = Time.unscaledDeltaTime / Fade;
        a.volume = Mathf.MoveTowards(a.volume, Volume, step);
        b.volume = Mathf.MoveTowards(b.volume, 0f, step);
        if (b.volume <= 0f && b.isPlaying) b.Stop();
    }
}
