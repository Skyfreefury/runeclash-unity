using System.Collections.Generic;
using UnityEngine;

/// Piezas de interfaz dibujadas por IA (Tools/art_pipeline.py, ui_kit) para el HUD y el menú, que usan IMGUI.
/// Las texturas viven en Resources/UI a 3 píxeles de pantalla por píxel de arte.
/// Si falta una textura se dibuja el rectángulo de color de antes.
public static class UiSkin
{
    static readonly Dictionary<string, Texture2D> Cache = new();
    static GUIStyle panel, barFrame, barFill;

    static Font font;
    static bool fontTried;

    /// Fuente pixel de la interfaz (Resources/Fonts/Jersey10, licencia OFL). Se llama al principio de cada
    /// OnGUI, antes de crear estilos, para que todos la hereden de GUI.skin.
    public static void ApplyFont()
    {
        if (!fontTried)
        {
            fontTried = true;
            font = Resources.Load<Font>("Fonts/Jersey10");
        }
        if (font != null && GUI.skin.font != font) GUI.skin.font = font;
    }

    public static Texture2D Tex(string name)
    {
        if (!Cache.TryGetValue(name, out var t))
        {
            t = Resources.Load<Texture2D>($"UI/{name}");
            Cache[name] = t;
        }
        return t;
    }

    /// Estilo de 9 trozos: las esquinas (border píxeles) no se estiran.
    static GUIStyle Sliced(ref GUIStyle style, string name, int border)
    {
        if (style != null) return style;
        var tex = Tex(name);
        if (tex == null) return null;
        style = new GUIStyle { border = new RectOffset(border, border, border, border) };
        style.normal.background = tex;
        return style;
    }

    /// Panel de piedra con esquinas doradas sobre un fondo oscuro translúcido.
    public static void Panel(Rect r, Color fill)
    {
        Fill(new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18), fill);
        var s = Sliced(ref panel, "panel", 27);
        if (s != null && Event.current.type == EventType.Repaint) s.Draw(r, false, false, false, false);
        else if (s == null) Fill(r, fill);
    }

    /// Barra con marco: el relleno es una textura en grises teñida con el color.
    public static void Bar(Rect r, float fill01, Color color)
    {
        var frame = Sliced(ref barFrame, "bar_frame", 9);
        var inner = Sliced(ref barFill, "bar_fill", 3);
        if (frame == null || inner == null)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fill01), r.height), color);
            return;
        }
        if (Event.current.type != EventType.Repaint) return;
        frame.Draw(r, false, false, false, false);
        float w = (r.width - 12f) * Mathf.Clamp01(fill01);
        if (w < 1f) return;
        var old = GUI.color;
        GUI.color = color;
        inner.Draw(new Rect(r.x + 6f, r.y + 6f, w, r.height - 12f), false, false, false, false);
        GUI.color = old;
    }

    /// Icono centrado en el rectángulo, conservando la proporción.
    public static bool Icon(Rect r, string name, float alpha = 1f)
    {
        var tex = Tex(name);
        if (tex == null) return false;
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        GUI.color = old;
        return true;
    }

    /// Botón de piedra de 9 trozos (Resources/UI/btn*.png). Con el estado "on" (toggles marcados) se ve dorado;
    /// el principal es turquesa. Sin texturas devuelve el botón por defecto con ese tamaño de letra.
    public static GUIStyle ButtonStyle(int fontSize, bool primary = false)
    {
        string baseName = primary ? "btn_primary" : "btn";
        var normal = Tex(baseName);
        if (normal == null) return new GUIStyle(GUI.skin.button) { fontSize = fontSize };
        var s = new GUIStyle
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleCenter,
            border = new RectOffset(12, 12, 9, 12),
            padding = new RectOffset(10, 10, 2, 6),
            clipping = TextClipping.Clip,
        };
        void State(GUIStyleState st, string tex, Color text)
        {
            st.background = Tex(tex) ?? normal;
            st.textColor = text;
        }
        var light = new Color(0.9f, 0.88f, 0.95f);
        State(s.normal, baseName, light);
        State(s.hover, $"{baseName}_hover", Color.white);
        State(s.active, $"{baseName}_hover_down", new Color(0.85f, 0.85f, 0.9f));
        State(s.focused, baseName, light);
        var gold = new Color(1f, 0.95f, 0.8f);
        State(s.onNormal, "btn_on", gold);
        State(s.onHover, "btn_on_hover", Color.white);
        State(s.onActive, "btn_on_down", gold);
        State(s.onFocused, "btn_on", gold);
        return s;
    }

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
