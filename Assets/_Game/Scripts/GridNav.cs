using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// Mapa de casillas transitables de un mapa: muros más rejas si están cerradas.
/// Da rutas A* y línea de visión a los bots. Cada mapa tiene el suyo; Instance es el del mapa activo.
public class GridNav : MonoBehaviour
{
    public static GridNav Instance { get; set; }

    [SerializeField] Tilemap walls;
    [SerializeField] Tilemap gates;

    BoundsInt bounds;
    bool[,] blocked;

    static readonly Vector2Int[] Dirs =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    void Awake() => Rebuild();

    /// Vuelve a leer muros y rejas (al cambiar de modo se abren o cierran carriles).
    public void Rebuild()
    {
        walls.CompressBounds();
        bounds = walls.cellBounds;
        blocked = new bool[bounds.size.x, bounds.size.y];
        bool gatesClosed = gates != null && gates.gameObject.activeInHierarchy;
        for (int x = 0; x < bounds.size.x; x++)
        for (int y = 0; y < bounds.size.y; y++)
        {
            var c = new Vector3Int(bounds.xMin + x, bounds.yMin + y, 0);
            blocked[x, y] = walls.HasTile(c) || (gatesClosed && gates.HasTile(c));
        }
    }

    public Vector2Int ToCell(Vector2 world)
    {
        var c = walls.WorldToCell(world);
        return new Vector2Int(c.x, c.y);
    }

    public Vector2 ToWorld(Vector2Int cell) => walls.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));

    public bool IsBlocked(Vector2Int cell)
    {
        int x = cell.x - bounds.xMin, y = cell.y - bounds.yMin;
        if (x < 0 || y < 0 || x >= bounds.size.x || y >= bounds.size.y) return true;
        return blocked[x, y];
    }

    /// Para rutas: además de muros, la base rival cuenta como pared.
    bool IsBlockedFor(Vector2Int cell, int team) =>
        IsBlocked(cell) || (team >= 0 && TeamBase.EnemyBaseAt(ToWorld(cell), team) != null);

    public bool IsWalkable(Vector2 world) => !IsBlocked(ToCell(world));

    /// Muestrea la recta cada cuarto de casilla; basta con casillas de 16 px.
    public bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        float dist = Vector2.Distance(from, to);
        int steps = Mathf.CeilToInt(dist / 0.25f);
        for (int i = 1; i < steps; i++)
            if (IsBlocked(ToCell(Vector2.Lerp(from, to, i / (float)steps)))) return false;
        return true;
    }

    /// Casilla transitable al azar a menos de "radius" casillas de "around".
    public Vector2 RandomWalkable(Vector2 around, int radius, int team = -1)
    {
        var c = ToCell(around);
        for (int i = 0; i < 30; i++)
        {
            var p = new Vector2Int(c.x + Random.Range(-radius, radius + 1), c.y + Random.Range(-radius, radius + 1));
            if (!IsBlockedFor(p, team)) return ToWorld(p);
        }
        return around;
    }

    /// A* en 8 direcciones. Las diagonales solo valen si las dos casillas laterales están libres,
    /// así el héroe no roza esquinas. Devuelve los centros de casilla sin la de salida.
    public List<Vector2> FindPath(Vector2 fromWorld, Vector2 toWorld, int team = -1, int maxNodes = 4000)
    {
        var path = new List<Vector2>();
        Vector2Int start = ToCell(fromWorld), goal = ToCell(toWorld);
        if (IsBlockedFor(goal, team)) goal = NearestFree(goal, team);
        if (start == goal) { path.Add(toWorld); return path; }

        var open = new List<Vector2Int> { start };
        var came = new Dictionary<Vector2Int, Vector2Int>();
        var g = new Dictionary<Vector2Int, float> { [start] = 0f };
        var closed = new HashSet<Vector2Int>();

        while (open.Count > 0 && closed.Count < maxNodes)
        {
            int bestI = 0;
            float bestF = float.MaxValue;
            for (int i = 0; i < open.Count; i++)
            {
                float f = g[open[i]] + Heuristic(open[i], goal);
                if (f < bestF) { bestF = f; bestI = i; }
            }
            var cur = open[bestI];
            open.RemoveAt(bestI);
            if (cur == goal) break;
            closed.Add(cur);

            foreach (var d in Dirs)
            {
                var n = cur + d;
                if (closed.Contains(n) || IsBlockedFor(n, team)) continue;
                if (d.x != 0 && d.y != 0 && (IsBlocked(new Vector2Int(cur.x + d.x, cur.y)) || IsBlocked(new Vector2Int(cur.x, cur.y + d.y)))) continue;
                float cost = g[cur] + (d.x != 0 && d.y != 0 ? 1.414f : 1f);
                if (g.TryGetValue(n, out float old) && old <= cost) continue;
                g[n] = cost;
                came[n] = cur;
                if (!open.Contains(n)) open.Add(n);
            }
        }

        if (!came.ContainsKey(goal)) return path;
        for (var c = goal; c != start; c = came[c]) path.Add(ToWorld(c));
        path.Reverse();
        return path;
    }

    static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dy) + 0.414f * Mathf.Min(dx, dy);
    }

    Vector2Int NearestFree(Vector2Int cell, int team)
    {
        for (int r = 1; r < 8; r++)
        for (int x = -r; x <= r; x++)
        for (int y = -r; y <= r; y++)
        {
            var c = new Vector2Int(cell.x + x, cell.y + y);
            if (!IsBlockedFor(c, team)) return c;
        }
        return cell;
    }
}
