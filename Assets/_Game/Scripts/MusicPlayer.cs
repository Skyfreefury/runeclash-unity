using UnityEngine;

/// Música de fondo (docs/MUSICA.md). Las pistas viven en Resources/Music y se eligen según lo que pasa:
/// menú, sala, combate en cada mapa, último minuto, y victoria o derrota al acabar.
/// Si una pista no existe se usa la del menú. Cambia de pista con un fundido de 1,5 s.
/// Repite todas las pistas menos victoria y derrota, que suenan una vez.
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
        if (m == null) return "musica_menu";
        if (m.State == MatchState.Sala) return "musica_sala";
        if (m.Ended) return LocalWon(m) ? "musica_victoria" : "musica_derrota";
        if (m.Remaining <= 60f) return "musica_ultimo_minuto";
        return m.IsTeamMode ? "musica_fortaleza" : "musica_coliseo";
    }

    /// Equipos: gana el equipo con más puntos. Todos contra todos: gana quien tenga la puntuación más alta.
    static bool LocalWon(MatchManager m)
    {
        var me = HeroController.Local;
        if (me == null) return false;
        if (m.IsTeamMode) return MatchManager.WinningTeam() == me.Team;
        foreach (var h in HeroController.All)
            if (h != me && h.Score > me.Score) return false;
        return true;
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
            a.loop = clip.name != "musica_victoria" && clip.name != "musica_derrota";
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
