using System.Collections.Generic;
using UnityEngine;

/// Base de un equipo (ERS RF-32 y RF-33). Los rivales no pueden entrar: su dueño los empuja fuera.
/// Dentro de su base, cada héroe recupera 1 de vida cada 2 s.
public class TeamBase : MonoBehaviour
{
    public static readonly List<TeamBase> All = new();

    [SerializeField] int team;
    [SerializeField] Vector2 size = new(10f, 20f);

    public int Team => team;
    public float HealInterval => 2f;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    Rect Area => new((Vector2)transform.position - size / 2f, size);

    bool IsActiveMap => MapDefinition.Active != null && MapDefinition.Active.Contains(transform);

    public bool Contains(Vector2 point) => Area.Contains(point);

    /// Base rival que contiene el punto, o null. Solo en modos por equipos.
    public static TeamBase EnemyBaseAt(Vector2 point, int heroTeam)
    {
        if (!TeamMode) return null;
        foreach (var b in All)
            if (b.IsActiveMap && b.team != heroTeam && b.Contains(point)) return b;
        return null;
    }

    public static bool InOwnBase(Vector2 point, int heroTeam)
    {
        if (!TeamMode) return false;
        foreach (var b in All)
            if (b.IsActiveMap && b.team == heroTeam && b.Contains(point)) return true;
        return false;
    }

    static bool TeamMode => MatchManager.Instance != null && MatchManager.Instance.IsTeamMode;

    /// Punto más cercano fuera de la base, a 0,1 casillas del borde.
    public Vector2 PushOut(Vector2 point)
    {
        var r = Area;
        float left = point.x - r.xMin, right = r.xMax - point.x, bottom = point.y - r.yMin, top = r.yMax - point.y;
        float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
        if (min == left) return new Vector2(r.xMin - 0.1f, point.y);
        if (min == right) return new Vector2(r.xMax + 0.1f, point.y);
        if (min == bottom) return new Vector2(point.x, r.yMin - 0.1f);
        return new Vector2(point.x, r.yMax + 0.1f);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = team == 0 ? new Color(0.3f, 0.5f, 1f, 0.4f) : new Color(1f, 0.3f, 0.3f, 0.4f);
        Gizmos.DrawCube(transform.position, size);
    }
}
