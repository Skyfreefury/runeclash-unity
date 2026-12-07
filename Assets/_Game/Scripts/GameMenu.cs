using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// Menú principal y sala de espera provisionales (ERS 3.1).
/// Crear partida abre el servidor en el puerto UDP 7778; Unirse conecta por IP en menos de 5 s o avisa;
/// Práctica abre una partida local contra bots. Si se cae el anfitrión, vuelve al menú con un aviso.
public class GameMenu : MonoBehaviour
{
    public const ushort Port = 7778;

    [SerializeField] GameObject matchPrefab;

    public static GameMenu Instance { get; private set; }

    string playerName;
    string address = "127.0.0.1";
    string joinCode = "";
    /// Código de la sala online abierta por este anfitrión; vacío en partidas por IP.
    public string RoomCode { get; private set; } = "";
    string message;
    int classIndex;
    bool connecting;
    bool practice;
    GUIStyle title, label, button, primary, field, small, heading, tab;
    bool showHelp;
    int helpTab;
    int powersClass;
    static readonly string[] HelpTabs = { "Partida", "Controles", "Clases", "Modos", "Poderes" };

    NetworkManager Net => NetworkManager.Singleton;
    public bool InGame => Net != null && (Net.IsServer || Net.IsConnectedClient);

    void Awake()
    {
        Instance = this;
        playerName = PlayerPrefs.GetString("player_name", "Jugador");
    }

    void Start()
    {
        // Antes de conectar se ve el mapa de todos contra todos detrás del menú.
        MapDefinition.ActivateFor(MatchMode.TodosContraTodos);
        Net.ConnectionApprovalCallback = Approve;
        Net.OnClientStopped += OnClientStopped;
        Net.OnClientConnectedCallback += OnConnected;
    }

    void Update()
    {
        var m = MatchManager.Instance;
        if (m != null && m.Ended && Net.IsServer && UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.rKey.wasPressedThisFrame) m.ReturnToLobby();
    }

    // ---------- Acciones ----------

    public void Host(bool practiceMode)
    {
        practice = practiceMode;
        SaveName();
        RoomCode = "";
        var transport = (UnityTransport)Net.NetworkConfig.NetworkTransport;
        transport.SetConnectionData("127.0.0.1", Port, practiceMode ? "127.0.0.1" : "0.0.0.0");
        if (!Net.StartHost())
        {
            message = $"No se pudo abrir el puerto {Port}. ¿Hay otra partida abierta?";
            return;
        }
        SpawnMatch(practiceMode);
    }

    /// Sala por internet: pide un código a Unity Relay y abre la partida a través de su servidor.
    public async void HostOnline()
    {
        practice = false;
        SaveName();
        connecting = true;
        message = "Creando sala online...";
        try
        {
            var transport = (UnityTransport)Net.NetworkConfig.NetworkTransport;
            RoomCode = await OnlineRelay.Host(transport, MatchManager.MaxPlayers - 1);
        }
        catch (Exception e)
        {
            connecting = false;
            message = "No se pudo crear la sala online. ¿Hay conexión a internet?";
            Debug.LogWarning($"[Relay] {e.Message}");
            return;
        }
        connecting = false;
        if (!Net.StartHost())
        {
            message = "No se pudo abrir la sala online.";
            return;
        }
        message = null;
        Debug.Log($"[Relay] sala online abierta con el código {RoomCode}");
        SpawnMatch(false);
    }

    /// Entra en una sala online con el código que da el anfitrión.
    public async void JoinOnline(string code)
    {
        SaveName();
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length < 4) { message = "Escribe el código de la sala."; return; }
        connecting = true;
        message = "Buscando la sala...";
        try
        {
            var transport = (UnityTransport)Net.NetworkConfig.NetworkTransport;
            await OnlineRelay.Join(transport, code);
        }
        catch (Exception e)
        {
            connecting = false;
            message = $"No existe la sala {code} o ya está llena.";
            Debug.LogWarning($"[Relay] {e.Message}");
            return;
        }
        address = code;
        message = null;
        if (!Net.StartClient())
        {
            connecting = false;
            message = "No se pudo entrar en la sala online.";
            return;
        }
        StartCoroutine(JoinTimeout());
    }

    void SpawnMatch(bool practiceMode)
    {
        var match = Instantiate(matchPrefab);
        match.GetComponent<NetworkObject>().Spawn();
        StartCoroutine(SendInfoWhenReady());
        if (practiceMode) StartCoroutine(StartPracticeWhenReady());
    }

    public void Join(string ip)
    {
        SaveName();
        address = ip;
        var transport = (UnityTransport)Net.NetworkConfig.NetworkTransport;
        transport.SetConnectionData(ip, Port);
        message = null;
        connecting = true;
        if (!Net.StartClient())
        {
            connecting = false;
            message = "Dirección no válida.";
            return;
        }
        StartCoroutine(JoinTimeout());
    }

    IEnumerator JoinTimeout()
    {
        float t = 0f;
        float limit = address.Contains('.') ? 5f : 10f;
        while (t < limit && !Net.IsConnectedClient) { t += Time.unscaledDeltaTime; yield return null; }
        if (Net.IsConnectedClient) yield break;
        connecting = false;
        Net.Shutdown();
        message = address.Contains('.') ? $"No se pudo conectar con {address}:{Port} en 5 s." : $"No se pudo entrar en la sala {address} en 10 s.";
    }

    void OnConnected(ulong clientId)
    {
        if (clientId != Net.LocalClientId) return;
        connecting = false;
        if (!Net.IsServer) StartCoroutine(SendInfoWhenReady());
    }

    IEnumerator SendInfoWhenReady()
    {
        while (MatchManager.Instance == null || !MatchManager.Instance.IsSpawned) yield return null;
        MatchManager.Instance.SetInfoRpc(playerName, classIndex);
    }

    IEnumerator StartPracticeWhenReady()
    {
        while (MatchManager.Instance == null || !MatchManager.Instance.IsSpawned) yield return null;
        yield return null;
        MatchManager.Instance.SetSettings(3, 1, BotDifficulty.Normal);
        MatchManager.Instance.StartMatch();
    }

    void OnClientStopped(bool wasHost)
    {
        connecting = false;
        if (!wasHost && message == null) message = "Se perdió la conexión con el anfitrión.";
    }

    /// Acepta hasta 10 jugadores y solo mientras se está en la sala.
    void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        var m = MatchManager.Instance;
        bool full = m != null && m.Lobby.Count >= MatchManager.MaxPlayers;
        bool started = m != null && m.State != MatchState.Sala;
        bool isHost = request.ClientNetworkId == NetworkManager.ServerClientId;
        response.Approved = isHost || (!full && !started && !practice);
        response.Reason = full ? "La sala está llena." : started ? "La partida ya ha empezado." : null;
        response.CreatePlayerObject = false;
    }

    public void SetPlayerName(string value) => playerName = value;

    /// Abre o cierra la guía "Cómo jugar" en una pestaña (0 partida, 1 controles, 2 clases, 3 modos).
    public void ShowHelp(bool show, int tabIndex = 0)
    {
        showHelp = show;
        helpTab = tabIndex;
    }

    public void Leave()
    {
        Net.Shutdown();
        message = null;
    }

    void SaveName()
    {
        playerName = string.IsNullOrWhiteSpace(playerName) ? "Jugador" : playerName.Trim();
        if (playerName.Length > 20) playerName = playerName.Substring(0, 20);
        // La prueba automática no guarda su nombre en las preferencias del jugador.
        if (!System.Environment.GetCommandLineArgs().Contains("-autotest")) PlayerPrefs.SetString("player_name", playerName);
    }

    // ---------- Interfaz ----------

    void OnGUI()
    {
        UiSkin.ApplyFont();
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 22 };
        small ??= new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
        button ??= UiSkin.ButtonStyle(22);
        primary ??= UiSkin.ButtonStyle(24, true);
        tab ??= UiSkin.ButtonStyle(21);
        heading ??= new GUIStyle(GUI.skin.label) { fontSize = 26, normal = { textColor = new Color(0.47f, 0.94f, 0.86f) } };
        field ??= new GUIStyle(GUI.skin.textField) { fontSize = 22 };

        if (showHelp)
        {
            DrawHelp();
            return;
        }
        if (!InGame) DrawMainMenu();
        else if (MatchManager.Instance != null && MatchManager.Instance.State == MatchState.Sala) DrawLobby();
        else if (MatchManager.Instance != null && MatchManager.Instance.Ended) DrawEndButtons();
    }

    void DrawMainMenu()
    {
        // Arriba del todo en 720p para que los avisos de conexión quepan debajo de Salir.
        float w = 420, x = Screen.width / 2f - w / 2f, y = Mathf.Max(30f, (Screen.height - 700f) / 2f);
        Panel(new Rect(x - 20, y - 20, w + 40, 690));
        // Logo dibujado; si falta, el título en texto.
        if (!UiSkin.Icon(new Rect(x - 10, y - 14, w + 20, 76), "logo")) GUI.Label(new Rect(x, y, w, 50), "RUNECLASH", title);
        y += 70;
        GUI.Label(new Rect(x, y, 120, 30), "Nombre", label);
        playerName = GUI.TextField(new Rect(x + 120, y, w - 120, 32), playerName, 20, field);
        y += 50;
        GUI.enabled = !connecting;
        if (GUI.Button(new Rect(x, y, w, 42), "Crear sala online", primary)) HostOnline();
        GUI.enabled = true;
        y += 50;
        GUI.Label(new Rect(x, y + 4, 120, 30), "Código", label);
        joinCode = GUI.TextField(new Rect(x + 120, y, w - 230, 32), joinCode, 8, field).ToUpperInvariant();
        GUI.enabled = !connecting;
        if (GUI.Button(new Rect(x + w - 100, y, 100, 32), connecting ? "..." : "Unirse", button)) JoinOnline(joinCode);
        GUI.enabled = true;
        y += 50;
        if (GUI.Button(new Rect(x, y, w, 36), "Crear partida en la red local (IP)", button)) Host(false);
        y += 46;
        GUI.Label(new Rect(x, y + 4, 120, 30), "IP", label);
        address = GUI.TextField(new Rect(x + 120, y, w - 230, 32), address, 40, field);
        GUI.enabled = !connecting;
        if (GUI.Button(new Rect(x + w - 100, y, 100, 32), connecting ? "..." : "Unirse", button)) Join(address.Trim());
        GUI.enabled = true;
        y += 50;
        if (GUI.Button(new Rect(x, y, w, 42), "Práctica contra bots", primary)) Host(true);
        y += 50;
        if (GUI.Button(new Rect(x, y, w, 40), "Cómo jugar", button)) showHelp = true;
        y += 50;
        // Opciones (RF-07): volumen y pantalla completa, guardados en las preferencias.
        GUI.Label(new Rect(x, y + 2, 120, 30), "Volumen", label);
        float vol = GUI.HorizontalSlider(new Rect(x + 120, y + 10, w - 190, 20), Sfx.Volume, 0f, 1f);
        GUI.Label(new Rect(x + w - 60, y + 2, 60, 30), $"{vol * 100f:0}%", label);
        if (Mathf.Abs(vol - Sfx.Volume) > 0.001f) Sfx.Volume = vol;
        y += 36;
        GUI.Label(new Rect(x, y + 2, 120, 30), "Música", label);
        float mus = GUI.HorizontalSlider(new Rect(x + 120, y + 10, w - 190, 20), MusicPlayer.Volume, 0f, 1f);
        GUI.Label(new Rect(x + w - 60, y + 2, 60, 30), $"{mus * 100f:0}%", label);
        if (Mathf.Abs(mus - MusicPlayer.Volume) > 0.001f) MusicPlayer.Volume = mus;
        y += 40;
        bool full = GUI.Toggle(new Rect(x, y, w, 34), Screen.fullScreen, Screen.fullScreen ? "Pantalla completa: sí" : "Pantalla completa: no", button);
        if (full != Screen.fullScreen) Screen.fullScreen = full;
        y += 44;
        if (GUI.Button(new Rect(x, y, w, 40), "Salir", button)) Application.Quit();
        y += 56;
        GUI.Label(new Rect(x, y - 4, w, 60), message ?? $"Online: comparte el código. Por IP: puerto UDP {Port}.", small);
    }

    void DrawLobby()
    {
        var m = MatchManager.Instance;
        var classes = HeroClasses();
        float w = 560, x = Screen.width / 2f - w / 2f, y = Screen.height * 0.12f;
        Panel(new Rect(x - 20, y - 20, w + 40, 700 + m.Lobby.Count * 4));
        GUI.Label(new Rect(x, y, w, 40), "Sala de espera", title);
        y += 56;
        // Sala online: el código que el anfitrión pasa a sus amigos.
        if (Net.IsServer && RoomCode.Length > 0)
        {
            GUI.Label(new Rect(x, y - 4, w - 190, 36), $"Código de sala: {RoomCode}", heading);
            if (GUI.Button(new Rect(x + w - 180, y - 4, 180, 32), "Copiar código", button)) GUIUtility.systemCopyBuffer = RoomCode;
            y += 40;
        }
        GUI.Label(new Rect(x, y, w, 26), $"Jugadores {m.Lobby.Count}/{MatchManager.MaxPlayers}   ·   Bots {m.BotCount}", label);
        y += 32;
        string mapName = MapDefinition.Active != null ? MapDefinition.Active.MapName : "?";
        GUI.Label(new Rect(x, y, w, 26), $"Modo: {MatchManager.ModeName(m.Mode)}  ·  {mapName}", label);
        y += 30;
        foreach (var e in m.Lobby)
        {
            string cls = classes != null && e.ClassIndex < classes.Length ? classes[e.ClassIndex].displayName : "?";
            string me = e.ClientId == Net.LocalClientId ? "  (tú)" : "";
            string host = e.ClientId == NetworkManager.ServerClientId ? "  [anfitrión]" : "";
            var old = GUI.color;
            if (m.IsTeamMode) GUI.color = MatchManager.TeamColors[Mathf.Clamp(e.Team, 0, 1)];
            string team = m.IsTeamMode ? $"[{MatchManager.TeamNames[Mathf.Clamp(e.Team, 0, 1)]}]  " : "";
            GUI.Label(new Rect(x + 10, y, w, 24), $"{team}{e.Name}{me}{host}  ·  {cls}", label);
            GUI.color = old;
            y += 26;
        }
        y += 10;

        if (classes != null)
        {
            GUI.Label(new Rect(x, y + 4, 120, 30), "Tu clase", label);
            if (GUI.Button(new Rect(x + 130, y, 40, 32), "<", button)) ChangeClass(-1, classes.Length);
            GUI.Label(new Rect(x + 180, y + 4, 200, 30), $"{classes[classIndex].displayName} ({classes[classIndex].role})", label);
            if (GUI.Button(new Rect(x + 400, y, 40, 32), ">", button)) ChangeClass(1, classes.Length);
            if (m.IsTeamMode && GUI.Button(new Rect(x + 450, y, 110, 32), "Equipo", button)) m.SwitchTeamRpc();
            y += 46;
        }

        if (Net.IsServer)
        {
            int bots = m.BotCount, dur = m.DurationIndex;
            var diff = m.Difficulty;
            var mode = m.Mode;
            GUI.Label(new Rect(x, y + 4, 120, 30), "Modo", label);
            for (int i = 0; i <= (int)MatchMode.Equipos5v5; i++)
            {
                var mm = (MatchMode)i;
                float bx = i == 0 ? x + 130 : x + 130 + 120 + (i - 1) * 75;
                float bw = i == 0 ? 112 : 70;
                if (GUI.Toggle(new Rect(bx, y, bw, 32), mode == mm, i == 0 ? "Todos" : MatchManager.ModeName(mm), button)) mode = mm;
            }
            if (mode != m.Mode) m.SetMode(mode);
            y += 40;
            var maps = MapDefinition.ForMode(m.Mode);
            if (maps.Count > 1)
            {
                GUI.Label(new Rect(x, y + 4, 120, 30), "Mapa", label);
                int map = m.MapIndex;
                for (int i = 0; i < maps.Count; i++)
                    if (GUI.Toggle(new Rect(x + 130 + i * 205, y, 195, 32), map == i, maps[i].MapName, button)) map = i;
                if (map != m.MapIndex) m.SetMap(map);
                y += 40;
            }
            if (m.IsTeamMode)
            {
                GUI.Label(new Rect(x, y + 4, 420, 30), $"Bots: rellenan hasta {m.TeamSize} por equipo", label);
                if (GUI.Button(new Rect(x + 420, y, 140, 32), "Equilibrar", button)) m.Balance();
            }
            else
            {
                GUI.Label(new Rect(x, y + 4, 120, 30), "Bots", label);
                if (GUI.Button(new Rect(x + 130, y, 40, 32), "-", button)) bots--;
                GUI.Label(new Rect(x + 190, y + 4, 60, 30), bots.ToString(), label);
                if (GUI.Button(new Rect(x + 240, y, 40, 32), "+", button)) bots++;
            }
            y += 40;
            GUI.Label(new Rect(x, y + 4, 120, 30), "Duración", label);
            for (int i = 0; i < MatchManager.Durations.Length; i++)
                if (GUI.Toggle(new Rect(x + 130 + i * 90, y, 80, 32), dur == i, $"{MatchManager.Durations[i] / 60f:0} min", button)) dur = i;
            y += 40;
            GUI.Label(new Rect(x, y + 4, 120, 30), "Dificultad", label);
            string[] names = { "Fácil", "Normal", "Difícil" };
            for (int i = 0; i < 3; i++)
                if (GUI.Toggle(new Rect(x + 130 + i * 110, y, 100, 32), (int)diff == i, names[i], button)) diff = (BotDifficulty)i;
            y += 50;
            if (bots != m.BotCount || dur != m.DurationIndex || diff != m.Difficulty) m.SetSettings(Mathf.Max(0, bots), dur, diff);
            bool ok = m.CanStart(out string reason);
            GUI.enabled = ok;
            if (GUI.Button(new Rect(x, y, w, 46), "Empezar partida", primary)) m.StartMatch();
            GUI.enabled = true;
            if (!ok) GUI.Label(new Rect(x, y + 46, w, 24), reason, small);
        }
        else
        {
            GUI.Label(new Rect(x, y, w, 30), "Esperando a que el anfitrión empiece la partida...", label);
            y += 50;
        }
        y += 56;
        if (GUI.Button(new Rect(x, y, 200, 38), "Salir de la sala", button)) Leave();
        if (GUI.Button(new Rect(x + w - 200, y, 200, 38), "Cómo jugar", button)) showHelp = true;
    }

    // ---------- Cómo jugar ----------

    /// Guía corta en 4 pestañas: cómo se gana, teclas, las 8 clases con sus habilidades y los modos.
    void DrawHelp()
    {
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            showHelp = false;
            Event.current.Use();
            return;
        }
        float w = Mathf.Min(820, Screen.width - 60), h = Mathf.Min(600, Screen.height - 60);
        float x = Screen.width / 2f - w / 2f, y = Screen.height / 2f - h / 2f;
        Panel(new Rect(x - 10, y - 10, w + 20, h + 20));
        GUI.Label(new Rect(x, y + 4, w, 50), "Cómo jugar", title);
        float tw = (w - 30) / HelpTabs.Length;
        for (int i = 0; i < HelpTabs.Length; i++)
            if (GUI.Toggle(new Rect(x + 10 + i * tw, y + 64, tw - 8, 38), helpTab == i, HelpTabs[i], tab)) helpTab = i;
        var body = new Rect(x + 24, y + 118, w - 48, h - 180);
        switch (helpTab)
        {
            case 0: HelpLines(body, new[]
            {
                ("Objetivo", "Gana quien tenga más puntos al acabar el tiempo. Cada baja da 3 puntos y cada runa que llevas encima da 1."),
                ("Runas", "Están por el mapa. Si mueres, sueltas las que llevas y cualquiera puede cogerlas."),
                ("Cajas y cofres", "Rómpelos para conseguir esquirlas, vida y energía. Cada 5 esquirlas subes de nivel y eliges 1 de 3 mejoras."),
                ("Tu arma", "Mejora sola con bajas o con el tiempo. La última, la legendaria, se forja con runas (tecla B)."),
                ("Energía", "Atacar gasta energía. Los orbes azules la recargan y los rojos curan."),
                ("Racha", "Con 3 bajas seguidas sin morir entras en racha: tu anillo arde y sales en el minimapa. Quien te corte la racha gana 3 puntos más."),
            }); break;
            case 1: HelpLines(body, new[]
            {
                ("WASD", "Moverse"),
                ("Ratón", "Apuntar"),
                ("Clic izquierdo", "Atacar con el arma"),
                ("Q  y  E", "Habilidades cortas de tu clase"),
                ("Clic derecho", "Habilidad principal de tu clase"),
                ("Espacio", "Esquivar: voltereta (cuerpo a cuerpo) o salto atrás (distancia); las balas te atraviesan"),
                ("1, 2, 3", "Elegir mejora al subir de nivel"),
                ("B", "Forjar el arma legendaria"),
                ("Tab", "Tabla de puntos, mejoras y habilidades"),
            }, 240); break;
            case 2: HelpClasses(body); break;
            case 4: HelpPowers(body); break;
            default: HelpLines(body, new[]
            {
                ("Todos contra todos", "Hasta 10 jugadores, cada uno por su cuenta. Mapas: Coliseo en ruinas y Sala de pruebas."),
                ("Por equipos", "De 2v2 a 5v5, azul contra rojo en la Fortaleza partida. En tu base te curas y el rival no puede entrar."),
                ("Carriles", "En 2v2 y 3v3 las rejas cierran los carriles norte y sur, y se lucha por el centro."),
                ("Bots", "Rellenan los huecos. El anfitrión elige cuántos y su dificultad."),
                ("Práctica", "Partida local contra 3 bots para probar clases."),
            }, 230); break;
        }
        if (GUI.Button(new Rect(x + w / 2f - 110, y + h - 52, 220, 42), "Cerrar", primary)) showHelp = false;
    }

    /// Poderes de una clase: Q, E, principal, pasiva y esquiva, con su explicación. Flechas para cambiar de clase.
    void HelpPowers(Rect r)
    {
        var classes = HeroClasses();
        if (classes == null || classes.Length == 0) return;
        powersClass = (powersClass % classes.Length + classes.Length) % classes.Length;
        var c = classes[powersClass];
        if (GUI.Button(new Rect(r.x, r.y - 6, 46, 36), "<", button)) powersClass--;
        if (GUI.Button(new Rect(r.xMax - 46, r.y - 6, 46, 36), ">", button)) powersClass++;
        GUI.Label(new Rect(r.x + 56, r.y - 8, r.width - 112, 30), $"{c.displayName}  ·  {c.role}", heading);
        float y = r.y + 40, iconSize = 40f, textX = r.x + 270;
        var nameStyle = new GUIStyle(heading) { wordWrap = false, clipping = TextClipping.Overflow };
        var rows = new (string key, string icon, string name, string text)[]
        {
            ("Q", c.quick != null ? $"skill_{c.quick.kind}" : null, c.quick != null ? c.quick.name : "-",
                c.quick != null ? $"{c.quick.description} Recarga {c.quick.cooldown:0.#} s." : ""),
            ("E", c.extra != null ? $"skill_{c.extra.kind}" : null, c.extra != null ? c.extra.name : "-",
                c.extra != null ? $"{c.extra.description} Recarga {c.extra.cooldown:0.#} s." : ""),
            ("Clic derecho", $"skill_{c.skill}", c.skillName, $"{MainSkillText(c)} Recarga {c.skillCooldown:0.#} s."),
            ("Pasiva", null, PassiveName(c), PassiveText(c)),
            ("Espacio", null, c.rollDodge ? "Voltereta" : "Salto atrás",
                c.rollDodge ? "Rueda hacia donde te mueves. Las balas te atraviesan mientras dura."
                            : "Salta hacia atrás, lejos de donde apuntas. Las balas te atraviesan mientras dura."),
        };
        foreach (var (key, icon, name, text) in rows)
        {
            var ir = new Rect(r.x, y, iconSize, iconSize);
            if (icon == null || !UiSkin.Icon(ir, icon)) UiSkin.Fill(ir, new Color(0f, 0f, 0f, 0.4f));
            GUI.Label(new Rect(r.x + iconSize + 8, y - 2, 140, 24), key, small);
            GUI.Label(new Rect(r.x + iconSize + 8, y + 16, textX - r.x - iconSize - 12, 34), name, nameStyle);
            float th = small.CalcHeight(new GUIContent(text), r.xMax - textX);
            GUI.Label(new Rect(textX, y + 2, r.xMax - textX, th + 4), text, small);
            y += Mathf.Max(iconSize + 24f, th + 18f);
        }
    }

    static string PassiveName(ClassData c)
    {
        if (string.IsNullOrEmpty(c.passive)) return PassiveFallback(c).name;
        int k = c.passive.IndexOf(':');
        return k > 0 ? c.passive.Substring(0, k) : "Pasiva";
    }

    static string PassiveText(ClassData c)
    {
        if (string.IsNullOrEmpty(c.passive)) return PassiveFallback(c).text;
        int k = c.passive.IndexOf(':');
        return k > 0 ? c.passive.Substring(k + 1).Trim() : c.passive;
    }

    static (string name, string text) PassiveFallback(ClassData c) => c.skill switch
    {
        ClassSkill.MurallaDeEscudo => ("Firmeza", "No le afectan los empujones."),
        ClassSkill.Parpadeo => ("Erudito", "Recupera energía un 50% más rápido."),
        _ => ("-", ""),
    };

    /// Qué hace la habilidad principal (clic derecho), con los valores de la clase.
    static string MainSkillText(ClassData c) => c.skill switch
    {
        ClassSkill.MurallaDeEscudo => $"Levanta el escudo {c.skillDuration:0.#} s: bloquea las balas que le llegan de frente, pero anda más lento.",
        ClassSkill.Parpadeo => $"Se teletransporta {c.skillValue:0.#} casillas hacia la mira.",
        ClassSkill.Consagracion => "Crea una zona que cura a los aliados y daña a los rivales que la pisan.",
        ClassSkill.MartilloSagrado => "Martillazo de luz alrededor: daña y aturde a los rivales cercanos.",
        ClassSkill.Sombra => $"Se vuelve invisible {c.skillDuration:0.#} s. El primer golpe al salir de la sombra hace el doble.",
        ClassSkill.Cepo => "Pone una trampa oculta en el suelo que inmoviliza al rival que la pisa. Máximo 2.",
        ClassSkill.DrenarVida => $"Rayo de {c.skillDuration:0.#} s al rival más cercano (hasta {c.skillValue:0.#} casillas) que le roba vida.",
        ClassSkill.Egida => $"Escudo extra de {c.skillValue:0.#} sobre ella o sobre el aliado más cercano a la mira.",
        ClassSkill.Torreta => $"Coloca una torreta que dispara sola a los rivales durante {c.skillDuration:0.#} s.",
        ClassSkill.TormentaAcero => "Lanza varios tajos seguidos a su alrededor en 1 s.",
        ClassSkill.Furia => $"Durante {c.skillDuration:0.#} s ataca un 40% más rápido y la mitad de sus golpes la curan 1.",
        ClassSkill.RafagaPunos => $"Durante {c.skillDuration:0.#} s golpea 2,2 veces más rápido.",
        ClassSkill.AlzarMuertos => $"Levanta 3 esqueletos durante {c.skillDuration:0.#} s que persiguen y muerden a los rivales.",
        ClassSkill.TotemCuracion => $"Planta un tótem {c.skillDuration:0.#} s que cura 1 por segundo a los aliados cercanos.",
        ClassSkill.FormaOso => $"Se convierte en oso {c.skillDuration:0.#} s: +{c.skillValue:0.#} de escudo, más velocidad y zarpazos de 4 en lugar del arma.",
        _ => "",
    };

    void HelpLines(Rect r, (string key, string text)[] lines, float keyWidth = 190)
    {
        float y = r.y;
        foreach (var (key, text) in lines)
        {
            float th = small.CalcHeight(new GUIContent(text), r.width - keyWidth);
            GUI.Label(new Rect(r.x, y, keyWidth, 30), key, heading);
            GUI.Label(new Rect(r.x + keyWidth, y + 3, r.width - keyWidth, th + 4), text, small);
            y += Mathf.Max(34, th + 12);
        }
    }

    /// Las clases, una por fila: nombre y rol, y los iconos de Q, E y la habilidad principal con su nombre.
    void HelpClasses(Rect r)
    {
        var classes = HeroClasses();
        if (classes == null) return;
        int n = classes.Length;
        float rowH = Mathf.Min(54f, (r.height + 30f) / n), col = (r.width - 180f) / 3f;
        float iconSize = Mathf.Min(34f, rowH - 4f);
        for (int i = 0; i < n; i++)
        {
            var c = classes[i];
            float y = r.y - 14 + i * rowH;
            GUI.Label(new Rect(r.x, y, 180, 26), i < 9 ? $"{i + 1}. {c.displayName}" : c.displayName, heading);
            if (rowH >= 44f) GUI.Label(new Rect(r.x + 4, y + 21, 180, 22), c.role, small);
            float ix = r.x + 180;
            foreach (var (key, icon, name) in new[]
                     {
                         ("Q", c.quick != null ? $"skill_{c.quick.kind}" : null, c.quick != null ? c.quick.name : "-"),
                         ("E", c.extra != null ? $"skill_{c.extra.kind}" : null, c.extra != null ? c.extra.name : "-"),
                         ("Clic D", $"skill_{c.skill}", c.skillName),
                     })
            {
                var ir = new Rect(ix, y + 2, iconSize, iconSize);
                if (icon == null || !UiSkin.Icon(ir, icon)) UiSkin.Fill(ir, new Color(0f, 0f, 0f, 0.4f));
                GUI.Label(new Rect(ix + iconSize + 8, y + iconSize / 2f - 11f, col - iconSize - 10, 26), $"{key}  {name}", small);
                ix += col;
            }
        }
    }

    void DrawEndButtons()
    {
        if (!Net.IsServer) return;
        float y = Screen.height - 70;
        if (GUI.Button(new Rect(Screen.width / 2f - 150, y, 300, 42), "Volver a la sala", primary)) MatchManager.Instance.ReturnToLobby();
    }

    void ChangeClass(int delta, int count)
    {
        classIndex = (classIndex + delta + count) % count;
        MatchManager.Instance.SetInfoRpc(playerName, classIndex);
    }

    ClassData[] HeroClasses()
    {
        var prefabs = Net.NetworkConfig.Prefabs.Prefabs;
        foreach (var p in prefabs)
            if (p.Prefab != null && p.Prefab.TryGetComponent(out HeroController h) && !h.IsBot) return h.Classes;
        return null;
    }

    static void Panel(Rect r) => UiSkin.Panel(new Rect(r.x - 8, r.y - 8, r.width + 16, r.height + 16), new Color(0.07f, 0.05f, 0.10f, 0.88f));
}
