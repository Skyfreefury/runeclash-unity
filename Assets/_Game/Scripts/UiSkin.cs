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

    /// Fuente pixel de la interfaz (Resources/Fonts/PixelifySans, licencia OFL). Se llama al principio de cada
    /// OnGUI, antes de crear estilos, para que todos la hereden de GUI.skin.
    public static void ApplyFont()
    {
        if (!fontTried)
        {
            fontTried = true;
            font = Resources.Load<Font>("Fonts/PixelifySans");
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

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
