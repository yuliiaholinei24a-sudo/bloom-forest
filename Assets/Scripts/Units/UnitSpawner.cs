using UnityEngine;

[System.Serializable]
public class LaneConfig
{
    public string name = "Top path";
    [Tooltip("Точки дороги гравця. Порядок у списку не важливий: скрипт сам розставить їх зліва направо")]
    public Transform[] playerPath;
    [Tooltip("Точки дороги ворога. Порядок у списку не важливий: скрипт сам розставить їх справа наліво")]
    public Transform[] enemyPath;
    public Transform playerTower;
    public Transform enemyTower;
}

public class UnitSpawner : MonoBehaviour
{
    [SerializeField] LaneConfig[] lanes;
    [SerializeField] Transform playerMain;
    [SerializeField] Transform enemyMain;

    public int LaneCount { get { return lanes.Length; } }

    public int PlayerSpawned { get; private set; }
    public int EnemySpawned { get; private set; }

    public Vector2[] GetLanePath(int laneIndex, Team team)
    {
        if (lanes == null || laneIndex < 0 || laneIndex >= lanes.Length) return new Vector2[0];
        Transform[] pts = team == Team.Player ? lanes[laneIndex].playerPath : lanes[laneIndex].enemyPath;
        if (pts == null) return new Vector2[0];
        return BuildPath(pts, team);
    }

    public Tower GetLaneTower(int laneIndex, Team owner)
    {
        if (lanes == null || laneIndex < 0 || laneIndex >= lanes.Length) return null;
        Transform t = owner == Team.Player ? lanes[laneIndex].playerTower : lanes[laneIndex].enemyTower;
        return t != null ? t.GetComponent<Tower>() : null;
    }

    public string GetLaneName(int laneIndex)
    {
        if (lanes == null || laneIndex < 0 || laneIndex >= lanes.Length) return "";
        string laneName = lanes[laneIndex].name;
        if (string.IsNullOrEmpty(laneName) || System.Text.RegularExpressions.Regex.IsMatch(laneName, "[\u0400-\u04FF]"))
            return laneIndex == 0 ? "Top path" : "Bottom path";
        return laneName;
    }

    public Unit SpawnAtLaneStart(UnitData data, Team team, int laneIndex)
    {
        LaneConfig lane = lanes[laneIndex];
        Transform[] pts = team == Team.Player ? lane.playerPath : lane.enemyPath;
        return Spawn(data, team, laneIndex, BuildPath(pts, team)[0]);
    }

    public Unit Spawn(UnitData data, Team team, int laneIndex, Vector2 position)
    {
        LaneConfig lane = lanes[laneIndex];
        GameObject prefab = team == Team.Player ? data.playerPrefab : data.enemyPrefab;
        if (prefab == null)
        {
            Debug.LogError("У " + data.name + " не задано префаб для сторони " + team);
            return null;
        }

        Transform enemyTower = team == Team.Player ? lane.enemyTower : lane.playerTower;
        Transform enemyMainTf = team == Team.Player ? enemyMain : playerMain;

        Vector2[] path;
        if (data.isFlying)
        {
            path = new Vector2[] { enemyTower.position };
        }
        else
        {
            Transform[] pts = team == Team.Player ? lane.playerPath : lane.enemyPath;
            Vector2[] road = BuildPath(pts, team);
            path = new Vector2[road.Length + 1];
            road.CopyTo(path, 0);
            path[road.Length] = enemyTower.position;
        }

        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        Unit unit = go.GetComponent<Unit>();
        unit.Setup(data, team, path, enemyMainTf.position, laneIndex);
        UnitMovement mover = go.GetComponent<UnitMovement>();
        if (mover != null) mover.SetLaneTower(enemyTower.GetComponent<Tower>());

        if (team == Team.Player) PlayerSpawned++;
        else EnemySpawned++;
        return unit;
    }

    static Vector2[] BuildPath(Transform[] pts, Team team)
    {
        Vector2[] path = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) path[i] = pts[i].position;

        float dir = team.Direction();
        System.Array.Sort(path, (a, b) => (a.x * dir).CompareTo(b.x * dir));
        return path;
    }
}
