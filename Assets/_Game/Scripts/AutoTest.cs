using System.Collections;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

/// Prueba automática en red. Solo actúa si el ejecutable se lanza con -autotest.
///   -role host   abre la sala, espera a -waitclients clientes, pone -bots bots y empieza.
///   -role client se une a 127.0.0.1.
/// En los dos, el héroe propio lo maneja un bot. Al terminar, cada proceso escribe la tabla
/// tal como la ve; si coinciden, anfitrión y cliente están sincronizados.
public class AutoTest : MonoBehaviour
{
    string role = "host";
    string shotPath = "autotest";
    int waitClients = 1;
    string codeFile;
    int bots = 2;
    MatchMode mode = MatchMode.TodosContraTodos;
    int map;
    float leaveAfter = -1f;
    /// Grabación del tráiler: clase del héroe propio (-class) y sin interfaz (-nohud).
    int forceClass = -1;
    bool noHud;
    /// Grabación del tráiler: carpeta, segundo de partida en que empieza y segundos que dura (-record, -recordstart, -recordseconds).
    /// Guarda cada fotograma en JPG a 30 por segundo con el reloj del juego fijo, sin depender de otras ventanas.
    string recordDir;
    float recordStart = 8f;
    float recordSeconds = 20f;
    bool recording;
    int recordFrame;
    /// Captura del mapa entero desde arriba (-overview archivo.png) a los 3 s de partida.
    string overviewPath;
    int friendlyKills;
    int baseIntrusionFrames;
    int baseHealthChecks;
    int shotsTaken;
    float endedAt = -1f;
    bool logged;
    float realTime;
    int frames;
    int kills;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs();
        if (!args.Contains("-autotest")) return;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.runInBackground = true;
        var test = new GameObject("AutoTest").AddComponent<AutoTest>();
        test.role = Arg(args, "-role", "host");
        test.shotPath = Arg(args, "-shot", "autotest");
        test.waitClients = int.Parse(Arg(args, "-waitclients", "1"));
        test.codeFile = Arg(args, "-relaycode", null);
        test.bots = int.Parse(Arg(args, "-bots", "2"));
        test.mode = (MatchMode)int.Parse(Arg(args, "-mode", "0"));
        test.map = int.Parse(Arg(args, "-map", "0"));
        test.leaveAfter = float.Parse(Arg(args, "-leaveafter", "-1"), System.Globalization.CultureInfo.InvariantCulture);
        test.forceClass = int.Parse(Arg(args, "-class", "-1"));
        test.noHud = args.Contains("-nohud");
        MatchManager.SpreadBotClasses = args.Contains("-spreadclasses");
        MatchManager.SpreadOffset = int.Parse(Arg(args, "-classoffset", "0"));
        test.recordDir = Arg(args, "-record", null);
        test.overviewPath = Arg(args, "-overview", null);
        test.recordStart = float.Parse(Arg(args, "-recordstart", "8"), System.Globalization.CultureInfo.InvariantCulture);
        test.recordSeconds = float.Parse(Arg(args, "-recordseconds", "20"), System.Globalization.CultureInfo.InvariantCulture);
    }

    static string Arg(string[] args, string key, string fallback)
    {
        int i = System.Array.IndexOf(args, key);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    IEnumerator Start()
    {
        HeroController.KillHappened += (k, v) =>
        {
            kills++;
            if (k != null && k != v && k.Team == v.Team) friendlyKills++;
        };
        yield return new WaitForSeconds(0.5f);
        GameMenu.Instance.SetPlayerName(role == "host" ? "Anfitrión" : "Cliente");
        if (role == "menu")
        {
            // Captura del menú principal y de la sala de espera, sin jugar.
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot($"{shotPath}_menu.png");
            yield return new WaitForSeconds(0.5f);
            GameMenu.Instance.ShowHelp(true, 0);
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot($"{shotPath}_ayuda.png");
            yield return new WaitForSeconds(0.5f);
            GameMenu.Instance.ShowHelp(true, 2);
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot($"{shotPath}_clases.png");
            yield return new WaitForSeconds(0.5f);
            GameMenu.Instance.ShowHelp(false);
            GameMenu.Instance.HostOnline();
            yield return new WaitForSeconds(4f);
            ScreenCapture.CaptureScreenshot($"{shotPath}_lobby.png");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
            yield break;
        }
        if (role == "host")
        {
            // Con -relaycode la sala va por Unity Relay y el código se deja en ese archivo para el cliente.
            if (codeFile != null)
            {
                System.IO.File.Delete(codeFile);
                GameMenu.Instance.HostOnline();
                float w = 0f;
                while (GameMenu.Instance.RoomCode.Length == 0 && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
                Debug.Log($"[AutoTest] host: sala online {(GameMenu.Instance.RoomCode.Length > 0 ? GameMenu.Instance.RoomCode : "SIN CÓDIGO")}");
                System.IO.File.WriteAllText(codeFile, GameMenu.Instance.RoomCode);
            }
            else GameMenu.Instance.Host(false);
            float t = 0f;
            while ((MatchManager.Instance == null || MatchManager.Instance.Lobby.Count < 1 + waitClients) && t < 30f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            MatchManager.Instance.SetSettings(bots, 1, BotDifficulty.Normal);
            MatchManager.Instance.SetMode(mode);
            MatchManager.Instance.SetMap(map);
            yield return null;
            MatchManager.Instance.Balance();
            yield return new WaitForSeconds(0.5f);
            MatchManager.Instance.StartMatch();
            Debug.Log($"[AutoTest] host: sala con {MatchManager.Instance.Lobby.Count} jugadores, empieza la partida");
        }
        else
        {
            yield return new WaitForSeconds(1f);
            if (codeFile != null)
            {
                float w = 0f;
                while ((!System.IO.File.Exists(codeFile) || new System.IO.FileInfo(codeFile).Length == 0) && w < 30f) { w += Time.unscaledDeltaTime; yield return null; }
                string code = System.IO.File.Exists(codeFile) ? System.IO.File.ReadAllText(codeFile).Trim() : "";
                Debug.Log($"[AutoTest] client: entra en la sala online {code}");
                GameMenu.Instance.JoinOnline(code);
            }
            else GameMenu.Instance.Join("127.0.0.1");
        }

        // El héroe propio pasa a manejarlo un bot.
        while (HeroController.Local == null) yield return null;
        var hero = HeroController.Local;
        var brain = hero.gameObject.AddComponent<BotBrain>();
        hero.SetInput(brain);
        if (forceClass >= 0) brain.RequestClass(forceClass);
        if (noHud)
        {
            foreach (var hud in FindObjectsByType<Hud>(FindObjectsSortMode.None)) hud.enabled = false;
            if (GameMenu.Instance != null) GameMenu.Instance.enabled = false;
        }
        yield return null;
        Debug.Log($"[AutoTest] {role}: héroe propio {hero.DisplayName} ({hero.Class.displayName})");
    }

    IEnumerator Overview()
    {
        var cam = Camera.main;
        foreach (var b in cam.GetComponents<Behaviour>()) if (b != cam) b.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = float.Parse(Arg(System.Environment.GetCommandLineArgs(), "-overviewsize", "48"), System.Globalization.CultureInfo.InvariantCulture);
        var c = MapDefinition.Active.transform.position;
        cam.transform.position = new Vector3(c.x, c.y, -10f);
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(overviewPath);
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    void LateUpdate()
    {
        if (overviewPath != null && !recording && MatchManager.Instance != null && MatchManager.Instance.Playing && MatchManager.Instance.Elapsed >= 3f)
        {
            recording = true;
            StartCoroutine(Overview());
        }
        if (recordDir == null) return;
        var m = MatchManager.Instance;
        if (!recording && m != null && m.Playing && m.Elapsed >= recordStart)
        {
            recording = true;
            System.IO.Directory.CreateDirectory(recordDir);
            Time.captureFramerate = 30;
            StartCoroutine(Record());
        }
    }

    IEnumerator Record()
    {
        int total = Mathf.RoundToInt(recordSeconds * 30f);
        while (recordFrame < total)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(recordDir, $"f{recordFrame:00000}.jpg"), tex.EncodeToJPG(92));
            Destroy(tex);
            recordFrame++;
        }
        Debug.Log($"[AutoTest] grabados {recordFrame} fotogramas en {recordDir}");
        Application.Quit();
    }

    void Update()
    {
        realTime += Time.unscaledDeltaTime;
        frames++;
        var m = MatchManager.Instance;
        if (m == null || m.State == MatchState.Sala) return;

        // Prueba de RF-54: el cliente se va en mitad de la partida y un bot ocupa su puesto.
        if (leaveAfter > 0f && m.Playing && m.Elapsed > leaveAfter && role == "client")
        {
            var me = HeroController.Local;
            if (me != null) Debug.Log($"[AutoTest] client: se desconecta con bajas={me.Kills} runas={me.Runes} nivel={me.Level}");
            NetworkManager.Singleton.Shutdown();
            Application.Quit();
            leaveAfter = -1f;
            return;
        }

        // Nadie debería estar dentro de la base rival (ERS RF-32).
        if (m.Playing)
            foreach (var h in HeroController.All)
                if (h.IsAlive && TeamBase.EnemyBaseAt(h.transform.position, h.Team) != null) baseIntrusionFrames++;

        if (shotsTaken == 0 && m.Playing && m.Elapsed > m.Duration * 0.7f)
        {
            shotsTaken++;
            ScreenCapture.CaptureScreenshot($"{shotPath}_{role}_1.png");
        }
        if (m.Ended && endedAt < 0f) endedAt = realTime;
        if (shotsTaken == 1 && endedAt >= 0f && realTime - endedAt > 0.5f)
        {
            shotsTaken++;
            ScreenCapture.CaptureScreenshot($"{shotPath}_{role}_2.png");
        }

        // Los dos escriben la tabla a 1,5 s del final, antes de que el cliente se desconecte.
        if (!logged && endedAt >= 0f && realTime - endedAt > 1.5f)
        {
            logged = true;
            var net = NetworkManager.Singleton;
            ulong rtt = 0;
            if (!net.IsServer && net.NetworkConfig.NetworkTransport is UnityTransport utp) rtt = utp.GetCurrentRtt(NetworkManager.ServerClientId);
            Debug.Log($"[AutoTest] {role}: fps={frames / realTime:0} heroes={HeroController.All.Count} bajas_vistas={kills} rtt={rtt}ms");
            if (HeroController.UseCounts.Count > 0)
                Debug.Log($"[AutoTest] {role}: HABILIDADES " + string.Join(" ", HeroController.UseCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}")));
            Debug.Log($"[AutoTest] {role}: modo={MatchManager.ModeName(m.Mode)} mapa={MapDefinition.Active?.MapName} rejas={(MapDefinition.Active != null && MapDefinition.Active.LanesClosed)} " +
                      $"equipos={MatchManager.TeamScore(0)}-{MatchManager.TeamScore(1)} ganador={(m.IsTeamMode ? MatchManager.WinningTeam().ToString() : "-")} " +
                      $"bajas_aliadas={friendlyKills} fotogramas_en_base_rival={baseIntrusionFrames}");
            foreach (var h in MatchManager.Ranking())
                Debug.Log($"[AutoTest] {role}: TABLA {h.DisplayName}|equipo={h.Team}|{h.Class.displayName}|bajas={h.Kills}|muertes={h.Deaths}|runas={h.Runes}|puntos={h.Score}|armas={h.Unlocked.Count}|nivel={h.Level}|mejoras={h.Upgrades.Packed:X}");
        }
        if (endedAt >= 0f && realTime - endedAt > (role == "host" ? 4f : 2.5f))
        {
            enabled = false;
            Application.Quit();
        }
    }
}
