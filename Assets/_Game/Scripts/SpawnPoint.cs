using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Punto de aparición de un mapa. En todos contra todos se reaparece en el punto más alejado
/// de los rivales vivos (ERS RF-31). En equipos, dentro de la base propia (team 0 o 1).
public class SpawnPoint : MonoBehaviour
{
    static readonly List<SpawnPoint> Points = new();

    [Tooltip("-1: cualquiera (todos contra todos). 0 o 1: base de ese equipo.")]
    [SerializeField] int team = -1;

    void OnEnable() => Points.Add(this);
    void OnDisable() => Points.Remove(this);

    static IEnumerable<SpawnPoint> ActivePoints(int heroTeam)
    {
        var map = MapDefinition.Active;
        bool teams = MatchManager.Instance != null && MatchManager.Instance.IsTeamMode;
        return Points.Where(p => (map == null || map.Contains(p.transform)) && (!teams || p.team == heroTeam));
    }

    /// Punto inicial al empezar la partida, repartidos por orden dentro de lo que toca a ese equipo.
    public static Vector2 ForStart(int heroTeam, int orderInTeam)
    {
        var list = ActivePoints(heroTeam).ToList();
        return list.Count == 0 ? Vector2.zero : (Vector2)list[orderInTeam % list.Count].transform.position;
    }

    public static Vector2 PickFor(HeroController hero)
    {
        var list = ActivePoints(hero.Team).ToList();
        if (list.Count == 0) return Vector2.zero;
        SpawnPoint best = null;
        float bestScore = float.MinValue;
        foreach (var p in list)
        {
            float nearestEnemy = float.MaxValue;
            foreach (var other in HeroController.All)
            {
                if (!hero.IsEnemy(other) || !other.IsAlive) continue;
                nearestEnemy = Mathf.Min(nearestEnemy, Vector2.Distance(p.transform.position, other.transform.position));
            }
            // Un poco de azar para que no salga siempre en el mismo sitio.
            float score = nearestEnemy + Random.value * 2f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best.transform.position;
    }
}
