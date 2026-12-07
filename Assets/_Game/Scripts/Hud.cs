using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Interfaz provisional del prototipo (ERS RF-40 a RF-44): barras, armas de la clase con su requisito,
/// runas, puntos, forja, reloj, tramo de pérdida, avisos de bajas, tabla con Tab, podio final,
/// nombres y vida sobre los demás héroes.
/// Se sustituirá por una interfaz con arte propio en F8.
public class Hud : MonoBehaviour
{
    static readonly Color HealthColor = new(0.86f, 0.28f, 0.26f);
    static readonly Color ShieldColor = new(0.62f, 0.68f, 0.82f);
    static readonly Color EnergyColor = new(0.30f, 0.55f, 0.95f);
    static readonly Color PanelColor = new(0.07f, 0.05f, 0.10f, 0.78f);

    [SerializeField] HeroController hero;

    static readonly Color RuneColor = new(0.45f, 0.95f, 0.85f);

    readonly List<(string text, float time)> feed = new();
    string banner;
    float bannerUntil;
    float fps;
    int frames;
    float window;
    GUIStyle label, small, big, center, tiny;
    Camera cam;
    TrainingDummy[] dummies;

    void Awake()
    {
        QualitySettings.vSyncCount = 1;
        cam = Camera.main;
    }

    void OnEnable()
    {
        HeroController.KillHappened += OnKill;
        HeroController.StreakChanged += OnStreak;
    }

    void OnDisable()
    {
        HeroController.KillHappened -= OnKill;
        HeroController.StreakChanged -= OnStreak;
        if (MatchManager.Instance != null) MatchManager.Instance.ThirdChanged -= OnThird;
    }

    void OnThird(float loss)
    {
        banner = $"Ahora al morir se pierde el {loss * 100f:0}% de las runas";
        bannerUntil = Time.unscaledTime + 4f;
    }

    void Start()
    {
        dummies = FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None);
        if (MatchManager.Instance != null) MatchManager.Instance.ThirdChanged += OnThird;
    }

    /// Racha: cartel grande al entrar en racha y línea en el registro al cortarla.
    void OnStreak(HeroController hero, bool started, HeroController by)
    {
        if (hero == null) return;
        if (started)
        {
            banner = hero == HeroController.Local ? "¡Estás en racha! Tu baja vale el doble" : $"{hero.DisplayName} está en racha: su baja vale el doble";
            bannerUntil = Time.unscaledTime + 3f;
            feed.Add(($"{hero.DisplayName} está en racha", Time.unscaledTime));
        }
        else if (by != null)
        {
            feed.Add(($"{by.DisplayName} cortó la racha de {hero.DisplayName} (+3)", Time.unscaledTime));
        }
        if (feed.Count > 5) feed.RemoveAt(0);
    }

    void OnKill(HeroController killer, HeroController victim)
    {
        if (killer != null && killer == HeroController.Local) Sfx.Play("kill", 0.9f, 0f);
        string text = killer != null && killer != victim ? $"{killer.DisplayName} eliminó a {victim.DisplayName}" : $"{victim.DisplayName} ha caído";
        feed.Add((text, Time.unscaledTime));
        if (feed.Count > 5) feed.RemoveAt(0);
    }

    void Update()
    {
        frames++;
        window += Time.unscaledDeltaTime;
        if (window < 0.5f) return;
        fps = frames / window;
        frames = 0;
        window = 0f;
    }

    void OnGUI()
    {
        // Solo en partida; el menú y la sala los dibuja GameMenu.
        var m = MatchManager.Instance;
        if (m == null || m.State == MatchState.Sala) return;
        hero = HeroController.Local;
        UiSkin.ApplyFont();
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        small ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
        tiny ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        center ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        tinyLeft ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
        tinyCenter ??= new GUIStyle(tinyLeft) { alignment = TextAnchor.MiddleCenter };
        tinyRight ??= new GUIStyle(tinyLeft) { alignment = TextAnchor.MiddleRight };

        // Al terminar solo se ve el podio, sin el resto de la interfaz encima.
        if (m.Ended)
        {
            DrawPodium();
            return;
        }
        DrawWorldBars();
        DrawDamageNumbers();
        DrawFeed();
        if (hero == null || hero.Class == null)
        {
            if (m.Ended) DrawPodium();
            else if (Keyboard.current != null && Keyboard.current.tabKey.isPressed) DrawScoreboard();
            return;
        }
        DrawPlayerPanel();

        var match = MatchManager.Instance;
        if (match != null)
        {
            float t = match.Remaining;
            GUI.Label(new Rect(Screen.width / 2f - 150, 6, 300, 26), $"{(int)t / 60}:{(int)t % 60:00}", label.Centered());
            GUI.Label(new Rect(Screen.width / 2f - 200, 30, 400, 18), $"Al morir pierdes el {match.CurrentLoss * 100f:0}% de las runas", tinyCenter);
            if (match.IsTeamMode) DrawTeamScore(54);
        }
        DrawChoices();
        DrawMinimap();
        if (match != null && match.CentralChestSoon && !alertPlayed) { alertPlayed = true; Sfx.Play("alert", 1f, 0f); }
        if (match != null && !match.CentralChestSoon && !match.CentralChestJustOpened) alertPlayed = false;
        if (match != null && match.CentralChestSoon)
            GUI.Label(new Rect(0, Screen.height * 0.24f, Screen.width, 30), $"El cofre del centro se abre en {match.CentralChestAt - match.Elapsed:0} s", center);
        else if (match != null && match.CentralChestJustOpened)
            GUI.Label(new Rect(0, Screen.height * 0.24f, Screen.width, 30), "¡El cofre del centro está abierto!", center);
        if (banner != null && Time.unscaledTime < bannerUntil)
            GUI.Label(new Rect(0, Screen.height * 0.28f, Screen.width, 40), banner, big);
        GUI.Label(new Rect(Screen.width - 70, Screen.height - 22, 64, 20), $"{fps:0} FPS", tinyRight);
        // Los controles solo se ven los primeros 15 s de la partida.
        if (match != null && match.Elapsed < 15f)
            GUI.Label(new Rect(0, Screen.height * 0.7f, Screen.width, 24),
                "Clic izq. atacar   Q y E habilidades   Clic der. principal   Espacio esquivar   B forja   Tab tabla", center);

        if (hero.ToastLeft > 0f && !string.IsNullOrEmpty(hero.Toast))
            GUI.Label(new Rect(0, Screen.height * 0.18f, Screen.width, 30), hero.Toast, center);
        if (hero.Health.IsDead)
            GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60), $"Reapareces en {hero.RespawnLeft:0.0} s", big);
        if (match != null && match.Ended) DrawPodium();
        else if (Keyboard.current != null && Keyboard.current.tabKey.isPressed) DrawScoreboard();
    }

    /// HUD compacto: retrato y 4 barras finas abajo a la izquierda, armas y habilidad en casillas abajo
    /// en el centro, una línea de marcador arriba a la izquierda. Mejoras y requisitos van en la tabla (Tab).
    void DrawPlayerPanel()
    {
        var h = hero.Health;
        var e = hero.Energy;

        // Marcador en una línea y runas debajo.
        GUI.Label(new Rect(12, 8, 420, 22), $"{hero.Class.displayName}   Bajas {hero.Kills}   Muertes {hero.Deaths}   Puntos {hero.Score}", small);
        UiSkin.Icon(new Rect(12, 32, 14, 18), "rune");
        GUI.Label(new Rect(30, 30, 200, 22), $"{hero.Runes} runas", small);

        // Retrato y barras.
        float bx = 12, by = Screen.height - 76;
        UiSkin.Fill(new Rect(bx, by, 64, 64), new Color(0f, 0f, 0f, 0.55f));
        if (hero.Class.portrait != null) DrawSprite(new Rect(bx + 2, by + 2, 60, 60), hero.Class.portrait, 1f);
        float x = bx + 70, w = 150;
        ThinBar(new Rect(x, by + 2, w, 13), h.Current, h.MaxHealth, HealthColor, $"{h.Current}/{h.MaxHealth}");
        ThinBar(new Rect(x, by + 18, w, 13), h.Shield, h.MaxShield, ShieldColor, $"{h.Shield}/{h.MaxShield}");
        ThinBar(new Rect(x, by + 34, w, 13), e.Current, e.Max, EnergyColor, $"{Mathf.FloorToInt(e.Current)}/{e.Max}");
        int level = hero.Level;
        int inLevel = hero.Shards - level * UpgradeSet.ShardsPerLevel;
        bool maxed = level >= UpgradeSet.MaxLevel;
        ThinBar(new Rect(x, by + 50, w, 10), maxed ? 1 : inLevel, maxed ? 1 : UpgradeSet.ShardsPerLevel, ShardColor, null);
        GUI.Label(new Rect(x + w + 6, by + 45, 60, 20), $"Nv {level}", tinyLeft);

        // Casillas: el arma actual (la mejor desbloqueada), las habilidades Q y E y la principal.
        const float slot = 44, gap = 8;
        float total = slot * 5 + gap * 4 + 10;
        float sx = Screen.width / 2f - total / 2f, sy = Screen.height - slot - 14;
        var wr = new Rect(sx, sy, slot, slot);
        SlotFrame(wr, false);
        if (hero.ActiveWeapon != null && hero.ActiveWeapon.sprite != null)
            DrawSprite(new Rect(wr.x + 7, wr.y + 7, wr.width - 14, wr.height - 14), hero.ActiveWeapon.sprite, 1f);
        int tier = hero.Unlocked.Count;
        GUI.Label(new Rect(wr.x, wr.yMax - 2, wr.width, 14), $"{tier}/4", tinyCenter);

        float x0 = sx + slot + gap + 10;
        // Iconos en Resources/UI/skill_<habilidad>.png (Tools/art_pipeline.py, skill_icons).
        var cls = hero.Class;
        MiniSlot(new Rect(x0, sy, slot, slot), "Q", hero.QuickCooldownLeft, false, cls.quick != null ? $"skill_{cls.quick.kind}" : null);
        MiniSlot(new Rect(x0 + slot + gap, sy, slot, slot), "E", hero.ExtraCooldownLeft, false, cls.extra != null ? $"skill_{cls.extra.kind}" : null);
        MiniSlot(new Rect(x0 + (slot + gap) * 2, sy, slot, slot), "Clic D", hero.SkillCooldownLeft, hero.SkillActive, $"skill_{cls.skill}");
        MiniSlot(new Rect(x0 + (slot + gap) * 3, sy, slot, slot), "Esp", hero.DodgeCooldownLeft, hero.Dodging, cls.rollDodge ? "skill_Rodar" : "skill_SaltoAtras");

        // Barra de carga del arco y del Disparo letal sobre las casillas.
        float charge = Mathf.Max(hero.BowCharge01, hero.LethalCharge01);
        if (charge > 0f)
        {
            bool lethal = hero.LethalCharge01 > 0f;
            var cr = new Rect(Screen.width / 2f - 80, sy - 22, 160, 10);
            ThinBar(cr, Mathf.RoundToInt(charge * 20f), 20, lethal ? new Color(0.95f, 0.25f, 0.2f) : RuneColor, null);
            GUI.Label(new Rect(cr.x, cr.y - 18, cr.width, 18), lethal ? "Disparo letal" : charge >= 1f ? "Carga completa" : "Cargando", tinyCenter);
        }

        // Forja: solo cuando se puede forjar.
        var forge = hero.ForgeWeapon;
        if (forge != null && hero.CanForge && !hero.Unlocked.Contains(forge.weapon))
        {
            var old = GUI.color;
            GUI.color = RuneColor;
            GUI.Label(new Rect(0, sy - 56, Screen.width, 22), $"B: forjar {forge.weapon.displayName}", small.Centered());
            GUI.color = old;
        }
    }

    GUIStyle tinyLeft, tinyCenter, tinyRight;

    void SlotFrame(Rect r, bool lit)
    {
        UiSkin.Fill(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), new Color(0f, 0f, 0f, 0.55f));
        if (!UiSkin.Icon(r, lit ? "slot_on" : "slot")) UiSkin.Fill(r, lit ? RuneColor : PanelColor);
    }

    /// Casilla de habilidad: icono (o la tecla) cuando está lista; oscurecida y con los segundos mientras recarga.
    void MiniSlot(Rect r, string key, float cooldown, bool active, string icon)
    {
        SlotFrame(r, active);
        bool ready = cooldown <= 0f;
        var inner = new Rect(r.x + 7, r.y + 7, r.width - 14, r.height - 14);
        bool drawn = icon != null && UiSkin.Icon(inner, icon, ready ? 1f : 0.3f);
        var old = GUI.color;
        if (!ready) GUI.Label(r, $"{Mathf.CeilToInt(cooldown)}", center);
        else if (!drawn)
        {
            GUI.color = RuneColor;
            GUI.Label(r, key, center);
        }
        GUI.color = old;
        GUI.Label(new Rect(r.x, r.yMax - 2, r.width, 14), key, tinyCenter);
    }

    void ThinBar(Rect r, float value, float max, Color color, string text)
    {
        float fill = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        Box(r, new Color(0f, 0f, 0f, 0.65f));
        Box(new Rect(r.x + 1, r.y + 1, (r.width - 2) * fill, r.height - 2), color);
        if (text != null) GUI.Label(new Rect(r.x + 4, r.y - 1, r.width, r.height + 2), text, tinyLeft);
    }

    /// Dibuja un sprite (o su trozo de textura) dentro del rectángulo conservando la proporción.
    static void DrawSprite(Rect r, Sprite s, float alpha)
    {
        var tex = s.texture;
        var tr = s.textureRect;
        float aspect = tr.width / tr.height;
        var fit = r;
        if (aspect > r.width / r.height) { fit.height = r.width / aspect; fit.y += (r.height - fit.height) / 2f; }
        else { fit.width = r.height * aspect; fit.x += (r.width - fit.width) / 2f; }
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(fit, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
        GUI.color = old;
    }

    static readonly Color ShardColor = new(0.3f, 0.45f, 0.85f);
    bool alertPlayed;
    GUIStyle number;

    /// Minimapa (ERS RF-35): muros, cofres, compañeros, el propio héroe y los rivales marcados por la Cazadora.
    void DrawMinimap()
    {
        var map = MapDefinition.Active;
        if (map == null || map.Minimap == null) return;
        const float size = 120f;
        var b = map.CellBounds;
        float scale = size / Mathf.Max(b.size.x, b.size.y);
        var r = new Rect(Screen.width - size - 10, 10, b.size.x * scale, b.size.y * scale);
        Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0f, 0f, 0f, 0.7f));
        GUI.DrawTexture(r, map.Minimap, ScaleMode.StretchToFill);
        Vector2 ToMini(Vector2 world)
        {
            Vector2 local = world - (Vector2)map.transform.position;
            return new Vector2(r.x + (local.x - b.xMin) * scale, r.yMax - (local.y - b.yMin) * scale);
        }
        void Dot(Vector2 world, Color c, float s)
        {
            Vector2 p = ToMini(world);
            Box(new Rect(p.x - s / 2f, p.y - s / 2f, s, s), c);
        }
        foreach (var c in Chest.All)
            if (!c.IsOpen) Dot(c.transform.position, c.Central ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.85f, 0.3f), c.Central ? 7f : 4f);
        var m = MatchManager.Instance;
        bool teams = m != null && m.IsTeamMode;
        bool tracker = hero.Class != null && hero.Class.skill == ClassSkill.Cepo;
        foreach (var h in HeroController.All)
        {
            if (h == hero || !h.IsAlive) continue;
            if (teams && h.Team == hero.Team) Dot(h.transform.position, MatchManager.TeamColors[Mathf.Clamp(h.Team, 0, 1)], 5f);
            else if (tracker && h.Tracked) Dot(h.transform.position, new Color(1f, 0.25f, 0.25f), 5f);
            // Rival en racha: brilla en naranja en el minimapa de todos.
            else if (h.OnStreak && Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.4f) Dot(h.transform.position, new Color(1f, 0.5f, 0.1f), 7f);
        }
        if (hero.IsAlive) Dot(hero.transform.position, new Color(1f, 0.95f, 0.5f), 6f);
    }

    /// Números de daño (blancos), daño recibido (rojos) y curas (verdes) que suben y se desvanecen en 0,8 s.
    void DrawDamageNumbers()
    {
        if (cam == null) return;
        number ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        var list = DamageNumbers.Live;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var e = list[i];
            float age = Time.time - e.Born;
            if (age > 0.8f) { list.RemoveAt(i); continue; }
            Vector3 p = cam.WorldToScreenPoint(e.Position + new Vector2(0f, age * 0.9f));
            var color = e.Heal ? new Color(0.45f, 1f, 0.5f) : e.OnLocal ? new Color(1f, 0.4f, 0.4f) : Color.white;
            color.a = 1f - Mathf.Clamp01((age - 0.5f) / 0.3f);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(p.x - 29, Screen.height - p.y - 11, 60, 24), (e.Heal ? "+" : "") + e.Amount, number);
            GUI.color = color;
            GUI.Label(new Rect(p.x - 30, Screen.height - p.y - 12, 60, 24), (e.Heal ? "+" : "") + e.Amount, number);
            GUI.color = old;
        }
    }

    string UpgradeList()
    {
        var up = hero.Upgrades;
        var parts = new System.Collections.Generic.List<string>();
        for (int i = 0; i < UpgradeSet.Count; i++)
        {
            int n = up[(UpgradeKind)i];
            if (n > 0) parts.Add(n > 1 ? $"{UpgradeSet.Name((UpgradeKind)i)} x{n}" : UpgradeSet.Name((UpgradeKind)i));
        }
        return parts.Count == 0 ? "Sin mejoras" : string.Join(" · ", parts);
    }

    /// Elección de mejora al subir de nivel: 3 tarjetas abajo en el centro, teclas 1, 2 y 3. El juego sigue.
    void DrawChoices()
    {
        if (!hero.HasChoice) return;
        float w = 230, gap = 14, total = w * 3 + gap * 2;
        float x = Screen.width / 2f - total / 2f, y = Screen.height - 160;
        GUI.Label(new Rect(x, y - 28, total, 24), $"¡Nivel {hero.Level}! Elige una mejora", center);
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(x + i * (w + gap), y, w, 64);
            Box(r, new Color(0.1f, 0.12f, 0.2f, 0.85f));
            GUI.Label(new Rect(r.x, r.y + 4, w, 22), $"{i + 1}", center);
            GUI.Label(new Rect(r.x, r.y + 30, w, 24), UpgradeSet.Name(hero.Choice(i)), tiny);
        }
    }

    void DrawFeed()
    {
        float y = 140;
        for (int i = feed.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime - feed[i].time > 5f) continue;
            GUI.Label(new Rect(Screen.width - 330, y, 320, 18), feed[i].text, tinyRight);
            y += 18;
        }
    }

    /// Marcador de equipos: "Azul 35 - 28 Rojo" con el color de cada uno.
    void DrawTeamScore(float y)
    {
        var old = GUI.color;
        float cx = Screen.width / 2f;
        GUI.color = MatchManager.TeamColors[0];
        GUI.Label(new Rect(cx - 210, y, 200, 26), $"{MatchManager.TeamNames[0]} {MatchManager.TeamScore(0)}", label.Right());
        GUI.color = Color.white;
        GUI.Label(new Rect(cx - 10, y, 20, 26), "-", label.Centered());
        GUI.color = MatchManager.TeamColors[1];
        GUI.Label(new Rect(cx + 10, y, 200, 26), $"{MatchManager.TeamScore(1)} {MatchManager.TeamNames[1]}", label);
        GUI.color = old;
    }

    /// Tab: clasificación y, debajo, las mejoras y los requisitos de las armas bloqueadas del héroe propio.
    void DrawScoreboard()
    {
        var rows = MatchManager.Ranking();
        DrawTable(rows, Screen.height / 2f, "Clasificación");
        if (hero == null || hero.Class == null) return;
        float y = Screen.height / 2f - 30 - rows.Length * 13 + 66 + rows.Length * 26 + 16;
        var r = new Rect(Screen.width / 2f - 300, y, 600, 22);
        GUI.Label(r, UpgradeList(), small.Centered());
        // Habilidades de la clase y siguiente mejora de arma.
        var c = hero.Class;
        r.y += 22;
        GUI.Label(r, $"Q {c.quick.name}: {c.quick.description}", small.Centered());
        r.y += 20;
        GUI.Label(r, $"E {c.extra.name}: {c.extra.description}", small.Centered());
        r.y += 20;
        GUI.Label(r, $"Clic der. {c.skillName}", small.Centered());
        foreach (var u in c.weapons)
        {
            if (u.weapon == null || hero.Unlocked.Contains(u.weapon)) continue;
            r.y += 20;
            GUI.Label(r, $"Siguiente arma: {u.weapon.displayName} ({u.Requirement})", small.Centered());
            break;
        }
    }

    /// ERS RF-43: podio con los 3 primeros y la tabla completa.
    void DrawPodium()
    {
        var ranking = MatchManager.Ranking();
        var r = new Rect(Screen.width / 2f - 300, 30, 600, 190);
        UiSkin.Panel(new Rect(r.x - 10, r.y - 10, r.width + 20, r.height + 20), PanelColor);
        var m = MatchManager.Instance;
        if (m != null && m.IsTeamMode)
        {
            // Equipos: gana el equipo con más puntos (suma de sus miembros).
            int w = MatchManager.WinningTeam();
            var old = GUI.color;
            if (w >= 0) GUI.color = MatchManager.TeamColors[w];
            GUI.Label(new Rect(r.x, r.y + 10, r.width, 40), w >= 0 ? $"Gana el equipo {MatchManager.TeamNames[w]}" : "Empate", big);
            GUI.color = old;
            DrawTeamScore(r.y + 80);
        }
        else GUI.Label(new Rect(r.x, r.y + 10, r.width, 40), "Fin de la partida", big);
        string[] places = { "1º", "2º", "3º" };
        for (int i = 0; m != null && !m.IsTeamMode && i < Mathf.Min(3, ranking.Length); i++)
        {
            var h = ranking[i];
            float x = r.x + 20 + i * 190;
            GUI.Label(new Rect(x, r.y + 70, 180, 30), $"{places[i]} {h.DisplayName}", label.Centered());
            GUI.Label(new Rect(x, r.y + 100, 180, 24), $"{h.Class.displayName}", small.Centered());
            GUI.Label(new Rect(x, r.y + 124, 180, 24), $"{h.Score} puntos", small.Centered());
        }
        bool host = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer;
        GUI.Label(new Rect(r.x, r.y + 158, r.width, 24), host ? "R: volver a la sala" : "Esperando al anfitrión", small.Centered());
        // La tabla empieza debajo del podio, sin taparlo.
        DrawTable(ranking, Mathf.Max(Screen.height * 0.62f, r.yMax + 52 + ranking.Length * 13), "Tabla final");
    }

    void DrawTable(HeroController[] rows, float centerY, string title)
    {
        var r = new Rect(Screen.width / 2f - 300, centerY - 30 - rows.Length * 13, 600, 66 + rows.Length * 26);
        UiSkin.Panel(new Rect(r.x - 10, r.y - 10, r.width + 20, r.height + 20), PanelColor);
        GUI.Label(new Rect(r.x + 16, r.y + 6, 560, 24), title, label);
        float[] cols = { 16, 230, 350, 420, 490, 550 };
        string[] heads = { "Jugador", "Clase", "Bajas", "Muertes", "Runas", "Puntos" };
        for (int c = 0; c < heads.Length; c++) GUI.Label(new Rect(r.x + cols[c], r.y + 32, 120, 22), heads[c], small);
        for (int i = 0; i < rows.Length; i++)
        {
            var h = rows[i];
            string[] vals = { h.DisplayName, h.Class.displayName, h.Kills.ToString(), h.Deaths.ToString(), h.Runes.ToString(), h.Score.ToString() };
            var old = GUI.color;
            var mm = MatchManager.Instance;
            if (mm != null && mm.IsTeamMode) GUI.color = MatchManager.TeamColors[Mathf.Clamp(h.Team, 0, 1)];
            if (h == hero) GUI.color = RuneColor;
            for (int c = 0; c < vals.Length; c++) GUI.Label(new Rect(r.x + cols[c], r.y + 56 + i * 26, 200, 24), vals[c], small);
            GUI.color = old;
        }
    }

    void DrawWorldBars()
    {
        if (cam == null) return;
        foreach (var other in HeroController.All)
        {
            if (other == hero || !other.IsAlive || other.Class == null || other.HiddenFromLocal) continue;
            Vector3 p = cam.WorldToScreenPoint(other.transform.position + new Vector3(0f, 1.15f, 0f));
            float x = p.x, y = Screen.height - p.y;
            GUI.Label(new Rect(x - 80, y - 22, 160, 18), other.Runes > 0 ? $"{other.DisplayName}  ({other.Runes} runas)" : other.DisplayName, tiny);
            Bar(new Rect(x - 24, y - 2, 48, 5), other.Health.Current, other.Health.MaxHealth, HealthColor, null);
            Bar(new Rect(x - 24, y + 4, 48, 3), other.Health.Shield, other.Health.MaxShield, ShieldColor, null);
        }
        if (dummies == null) return;
        foreach (var d in dummies)
        {
            if (d == null || d.Health.IsDead) continue;
            Vector3 p = cam.WorldToScreenPoint(d.transform.position + new Vector3(0f, 0.75f, 0f));
            Bar(new Rect(p.x - 24, Screen.height - p.y, 48, 6), d.Health.Current, d.Health.MaxHealth, HealthColor, null);
        }
    }

    void Bar(Rect r, float value, float max, Color color, string text)
    {
        float fill = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        // Las barras pequeñas sobre los héroes siguen siendo rectángulos lisos.
        if (r.height < 16f)
        {
            Box(r, new Color(0f, 0f, 0f, 0.6f));
            Box(new Rect(r.x, r.y, r.width * fill, r.height), color);
        }
        else UiSkin.Bar(r, fill, color);
        if (text != null) GUI.Label(new Rect(r.x + 10, r.y, r.width, r.height), text, small);
    }

    static void Box(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}

static class GuiStyleExtensions
{
    public static GUIStyle Centered(this GUIStyle style) => new(style) { alignment = TextAnchor.MiddleCenter };
    public static GUIStyle Right(this GUIStyle style) => new(style) { alignment = TextAnchor.MiddleRight };
}
