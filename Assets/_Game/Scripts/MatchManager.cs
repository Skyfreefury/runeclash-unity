using System;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// Jugador en la sala de espera (ERS RF-04).
public struct LobbyEntry : INetworkSerializable, IEquatable<LobbyEntry>
{
    public ulong ClientId;
    public FixedString32Bytes Name;
    public int ClassIndex;
    /// Equipo elegido en modos por equipos: 0 (azul) o 1 (rojo).
    public int Team;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref Name);
        serializer.SerializeValue(ref ClassIndex);
        serializer.SerializeValue(ref Team);
    }

    public bool Equals(LobbyEntry other) => ClientId == other.ClientId && Name.Equals(other.Name) && ClassIndex == other.ClassIndex && Team == other.Team;
}

/// Modos de juego (ERS 2.4). Los modos por equipos son siempre 2 equipos iguales.
public enum MatchMode
{
    TodosContraTodos,
    Equipos2v2,
    Equipos3v3,
    Equipos4v4,
    Equipos5v5,
}

public enum MatchState
{
    Sala,
    Jugando,
    Terminada,
}

/// Sala de espera y bucle de partida en red (ERS 2.1 a 2.3, RF-04, RF-05).
/// Lo crea el servidor al abrir la sala. El servidor lleva el reloj y decide el fin;
/// los clientes leen el estado de las variables de red.
public class MatchManager : NetworkBehaviour
{
    public static MatchManager Instance { get; private set; }

    /// Puntos por baja (ERS 2.2). Cada runa en el inventario vale 1.
    public const int PointsPerKill = 3;
    public const int MaxPlayers = 10;
    public static readonly float[] Durations = { 300f, 480f, 600f };

    [SerializeField] GameObject heroPrefab;
    [SerializeField] GameObject botPrefab;
    [Tooltip("Fracción de runas que se suelta al morir en cada tercio de la partida (ERS 2.3).")]
    [SerializeField] float[] lossByThird = { 0.3f, 0.5f, 0.7f };

    NetworkList<LobbyEntry> lobby;
    readonly NetworkVariable<MatchState> state = new(MatchState.Sala);
    readonly NetworkVariable<float> elapsed = new();
    readonly NetworkVariable<float> duration = new(480f);
    readonly NetworkVariable<int> botCount = new(3);
    readonly NetworkVariable<int> durationIndex = new(1);
    readonly NetworkVariable<int> botDifficulty = new((int)BotDifficulty.Normal);
    readonly NetworkVariable<MatchMode> mode = new(MatchMode.TodosContraTodos);
    readonly NetworkVariable<int> mapIndex = new();

    public static readonly string[] TeamNames = { "Azul", "Rojo" };
    public static readonly Color[] TeamColors = { new(0.35f, 0.6f, 1f), new(1f, 0.35f, 0.35f) };

    public NetworkList<LobbyEntry> Lobby => lobby;
    public MatchState State => state.Value;
    public bool Playing => state.Value == MatchState.Jugando;
    public bool Ended => state.Value == MatchState.Terminada;
    public float Duration => duration.Value;
    public float Elapsed => elapsed.Value;
    public float Remaining => Mathf.Max(0f, duration.Value - elapsed.Value);
    public int Third => Mathf.Clamp((int)(elapsed.Value / Mathf.Max(1f, duration.Value) * 3f), 0, 2);
    public float CurrentLoss => lossByThird[Third];
    public int BotCount => botCount.Value;
    public int DurationIndex => durationIndex.Value;
    public BotDifficulty Difficulty => (BotDifficulty)botDifficulty.Value;
    public MatchMode Mode => mode.Value;
    public int MapIndex => mapIndex.Value;
    /// Cofre del centro (RF-26): aviso 10 s antes de la mitad y 3 s después de abrirse.
    public float CentralChestAt => duration.Value * 0.5f;
    public bool CentralChestSoon => Playing && elapsed.Value >= CentralChestAt - 10f && elapsed.Value < CentralChestAt;
    public bool CentralChestJustOpened => Playing && elapsed.Value >= CentralChestAt && elapsed.Value < CentralChestAt + 3f;
    public bool IsTeamMode => mode.Value != MatchMode.TodosContraTodos;
    /// Jugadores por equipo en modos por equipos (2 a 5).
    public int TeamSize => IsTeamMode ? (int)mode.Value + 1 : 0;

    public static string ModeName(MatchMode m) => m == MatchMode.TodosContraTodos ? "Todos contra todos" : $"{(int)m + 1}v{(int)m + 1}";

    /// Puntos de un equipo: la suma de los de sus miembros (ERS 2.2).
    public static int TeamScore(int team) => HeroController.All.Where(h => h.Team == team).Sum(h => h.Score);
    public static int TeamKills(int team) => HeroController.All.Where(h => h.Team == team).Sum(h => h.Kills);

    /// Equipo ganador: más puntos; en empate, más bajas. -1 si siguen empatados.
    public static int WinningTeam()
    {
        int a = TeamScore(0), b = TeamScore(1);
        if (a != b) return a > b ? 0 : 1;
        int ka = TeamKills(0), kb = TeamKills(1);
        return ka == kb ? -1 : ka > kb ? 0 : 1;
    }

    /// Humanos en cada equipo según la sala.
    public int HumansInTeam(int team)
    {
        int n = 0;
        foreach (var e in lobby) if (e.Team == team) n++;
        return n;
    }

    /// La partida puede empezar: al menos 2 participantes y ningún equipo con más humanos que su tamaño.
    public bool CanStart(out string reason)
    {
        reason = null;
        if (IsTeamMode)
        {
            for (int t = 0; t < 2; t++)
                if (HumansInTeam(t) > TeamSize) { reason = $"El equipo {TeamNames[t]} tiene más de {TeamSize} jugadores."; return false; }
            return true;
        }
        if (lobby.Count + botCount.Value < 2) { reason = "Hace falta al menos 1 rival (pon bots)."; return false; }
        return true;
    }

    /// Se lanza en todos los ordenadores al cambiar de tramo con el nuevo porcentaje (ERS RF-44).
    public event Action<float> ThirdChanged;
    public event Action MatchEnded;

    /// Segundos de partida para desbloqueos.
    public static float Clock => Instance != null ? Instance.Elapsed : Time.timeSinceLevelLoad;

    int lastThird;
    bool wasEnded;
    float? durationOverride;

    void Awake()
    {
        lobby = new NetworkList<LobbyEntry>();
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-matchseconds");
        if (i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out float s)) durationOverride = s;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        MapDefinition.ActivateFor(mode.Value, mapIndex.Value);
        mode.OnValueChanged += (_, m) => MapDefinition.ActivateFor(m, mapIndex.Value);
        mapIndex.OnValueChanged += (_, i) => MapDefinition.ActivateFor(mode.Value, i);
        if (!IsServer) return;
        NetworkManager.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        foreach (var id in NetworkManager.ConnectedClientsIds) OnClientConnected(id);
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    public override void OnDestroy()
    {
        lobby?.Dispose();
        base.OnDestroy();
    }

    void Update()
    {
        if (IsServer && Playing)
        {
            elapsed.Value += Time.deltaTime;
            if (elapsed.Value >= duration.Value) state.Value = MatchState.Terminada;
        }

        if (Playing && Third != lastThird)
        {
            lastThird = Third;
            ThirdChanged?.Invoke(CurrentLoss);
        }
        if (Ended && !wasEnded) MatchEnded?.Invoke();
        wasEnded = Ended;
    }

    /// Runas que suelta un héroe que muere ahora: el porcentaje del tramo, redondeo hacia abajo, mínimo 1 si lleva alguna.
    public int RunesToDrop(int carried) => carried <= 0 ? 0 : Mathf.Max(1, Mathf.FloorToInt(carried * CurrentLoss));

    /// Clasificación: más puntos; en empate, más bajas (ERS 2.1, paso 7).
    /// En equipos agrupa por equipo (primero el ganador) y dentro de cada uno por puntos.
    public static HeroController[] Ranking()
    {
        var byScore = HeroController.All.OrderByDescending(h => h.Score).ThenByDescending(h => h.Kills);
        if (Instance == null || !Instance.IsTeamMode) return byScore.ToArray();
        int winner = Mathf.Max(0, WinningTeam());
        return byScore.OrderBy(h => h.Team == winner ? 0 : 1).ToArray();
    }

    // ---------- Sala (servidor) ----------

    void OnClientConnected(ulong clientId)
    {
        foreach (var e in lobby) if (e.ClientId == clientId) return;
        int team = HumansInTeam(0) <= HumansInTeam(1) ? 0 : 1;
        lobby.Add(new LobbyEntry { ClientId = clientId, Name = $"Jugador {lobby.Count + 1}", ClassIndex = 0, Team = team });
        ClampBots();
    }

    void OnClientDisconnected(ulong clientId)
    {
        for (int i = 0; i < lobby.Count; i++)
            if (lobby[i].ClientId == clientId) { lobby.RemoveAt(i); break; }
        // RF-54: en mitad de la partida un bot ocupa su puesto y conserva sus puntos. En la sala o al final, su héroe desaparece.
        foreach (var h in HeroController.All.ToArray())
        {
            if (h.IsBot || h.HumanClientId != clientId || !h.IsSpawned) continue;
            if (Playing) ReplaceWithBot(h);
            h.NetworkObject.Despawn();
        }
    }

    void ClampBots() => botCount.Value = Mathf.Clamp(botCount.Value, 0, MaxPlayers - lobby.Count);

    /// Cada jugador manda su nombre y su clase.
    [Rpc(SendTo.Server)]
    public void SetInfoRpc(FixedString32Bytes playerName, int classIndex, RpcParams rpc = default)
    {
        ulong id = rpc.Receive.SenderClientId;
        for (int i = 0; i < lobby.Count; i++)
        {
            if (lobby[i].ClientId != id) continue;
            var e = lobby[i];
            e.Name = UniqueName(playerName.ToString(), id);
            e.ClassIndex = classIndex;
            lobby[i] = e;
        }
    }

    /// Si otro jugador ya usa ese nombre, añade un número: "Jugador (2)".
    string UniqueName(string wanted, ulong id)
    {
        string name = string.IsNullOrWhiteSpace(wanted) ? "Jugador" : wanted.Trim();
        string candidate = name;
        for (int n = 2; lobby.Count > 0; n++)
        {
            bool taken = false;
            foreach (var e in lobby) if (e.ClientId != id && e.Name.ToString() == candidate) taken = true;
            if (!taken) break;
            candidate = $"{name} ({n})";
        }
        return candidate.Length > 30 ? candidate.Substring(0, 30) : candidate;
    }

    /// Cambio de equipo pedido por un jugador (RF-08).
    [Rpc(SendTo.Server)]
    public void SwitchTeamRpc(RpcParams rpc = default)
    {
        ulong id = rpc.Receive.SenderClientId;
        for (int i = 0; i < lobby.Count; i++)
        {
            if (lobby[i].ClientId != id) continue;
            var e = lobby[i];
            e.Team = 1 - e.Team;
            lobby[i] = e;
        }
    }

    /// Equilibrar (RF-08): reparte a los humanos alternando azul y rojo.
    public void Balance()
    {
        if (!IsServer) return;
        for (int i = 0; i < lobby.Count; i++)
        {
            var e = lobby[i];
            e.Team = i % 2;
            lobby[i] = e;
        }
    }

    public void SetMode(MatchMode value)
    {
        if (!IsServer || State != MatchState.Sala) return;
        bool teamsChanged = (value == MatchMode.TodosContraTodos) != (mode.Value == MatchMode.TodosContraTodos);
        if (teamsChanged) mapIndex.Value = 0;
        mode.Value = value;
    }

    public void SetMap(int index)
    {
        if (IsServer && State == MatchState.Sala) mapIndex.Value = Mathf.Clamp(index, 0, MapDefinition.ForMode(mode.Value).Count - 1);
    }

    /// Ajustes del anfitrión (RF-05): bots, duración y dificultad.
    public void SetSettings(int bots, int durIndex, BotDifficulty difficulty)
    {
        if (!IsServer) return;
        botCount.Value = bots;
        ClampBots();
        durationIndex.Value = Mathf.Clamp(durIndex, 0, Durations.Length - 1);
        botDifficulty.Value = (int)difficulty;
    }

    /// Empieza la partida. Todos contra todos: un equipo por héroe y bots hasta completar.
    /// Equipos: cada humano en el equipo que eligió y bots hasta llenar los 2 equipos.
    public void StartMatch()
    {
        if (!IsServer || Playing || !CanStart(out _)) return;
        MapDefinition.ActivateFor(mode.Value, mapIndex.Value);
        ClearHeroes();
        if (RuneSpawner.Instance != null) RuneSpawner.Instance.ResetForMatch();
        if (PropSpawner.Instance != null) PropSpawner.Instance.ResetForMatch();

        var order = new int[2];
        int ffaTeam = 0;
        foreach (var e in lobby)
        {
            int team = IsTeamMode ? e.Team : ffaTeam++;
            SpawnHero(heroPrefab, e.Name.ToString(), team, e.ClassIndex, e.ClientId, IsTeamMode ? order[team]++ : team);
        }

        string[] botNames = { "Ánima", "Brezo", "Cierzo", "Duna", "Espino", "Fragua", "Garza", "Hiedra", "Iris", "Jara" };
        int b = 0;
        if (IsTeamMode)
        {
            for (int t = 0; t < 2; t++)
                while (order[t] < TeamSize)
                    SpawnHero(botPrefab, $"Bot {botNames[b++ % botNames.Length]}", t, -1, null, order[t]++);
        }
        else
        {
            for (; b < botCount.Value && ffaTeam < MaxPlayers; b++, ffaTeam++)
                SpawnHero(botPrefab, $"Bot {botNames[b % botNames.Length]}", ffaTeam, SpreadBotClasses ? b + 1 + SpreadOffset : -1, null, ffaTeam);
        }

        duration.Value = durationOverride ?? Durations[durationIndex.Value];
        elapsed.Value = 0f;
        lastThird = 0;
        state.Value = MatchState.Jugando;
    }

    /// Prueba automática (-spreadclasses): cada bot lleva una clase distinta, en orden, para probarlas todas.
    public static bool SpreadBotClasses;
    /// Prueba automática (-classoffset N): la primera clase de los bots es la N+1.
    public static int SpreadOffset;

    void ReplaceWithBot(HeroController human)
    {
        var go = Instantiate(botPrefab, human.transform.position, Quaternion.identity);
        var bot = go.GetComponent<HeroController>();
        string name = human.DisplayName.Length > 24 ? human.DisplayName.Substring(0, 24) : human.DisplayName;
        bot.ServerSetup($"{name} (bot)", human.Team, Mathf.Max(0, Array.IndexOf(human.Classes, human.Class)));
        if (go.TryGetComponent(out BotBrain brain)) brain.SetDifficulty(Difficulty);
        go.GetComponent<NetworkObject>().Spawn(true);
        bot.TakeOverFrom(human);
    }

    void SpawnHero(GameObject prefab, string heroName, int team, int classIndex, ulong? owner, int order)
    {
        var go = Instantiate(prefab, SpawnPoint.ForStart(team, order), Quaternion.identity);
        var hero = go.GetComponent<HeroController>();
        hero.ServerSetup(heroName, team, classIndex >= 0 ? classIndex % hero.Classes.Length : UnityEngine.Random.Range(0, hero.Classes.Length));
        if (go.TryGetComponent(out BotBrain brain)) brain.SetDifficulty(Difficulty);
        var net = go.GetComponent<NetworkObject>();
        if (owner.HasValue) hero.HumanClientId = owner.Value;
        if (owner.HasValue) net.SpawnWithOwnership(owner.Value, true);
        else net.Spawn(true);
    }

    /// Tras el podio, el anfitrión vuelve a la sala (RF-43).
    public void ReturnToLobby()
    {
        if (!IsServer) return;
        ClearHeroes();
        if (RuneSpawner.Instance != null) RuneSpawner.Instance.ResetForMatch();
        if (PropSpawner.Instance != null) PropSpawner.Instance.Clear();
        state.Value = MatchState.Sala;
    }

    void ClearHeroes()
    {
        foreach (var h in HeroController.All.ToArray())
            if (h.IsSpawned) h.NetworkObject.Despawn();
    }
}
