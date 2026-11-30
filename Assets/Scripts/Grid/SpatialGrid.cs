using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class SpatialGrid : MonoBehaviour
{
    public enum GridCellType
    {
        Earth,
        Water
    }

    [Serializable]
    public class GridRow
    {
        public GridCellType[] cells = Array.Empty<GridCellType>();
    }

    #region Variables
    public int width;
    public int height;
    public float x; //punto de inicio en x y abajo z
    public float z;
    public float cellWidth;
    public float cellHeight;

    [SerializeField]
    [Tooltip("Each row contains width cells. Assign Earth or Water in the Inspector.")]
    private GridRow[] cellTypes;

    private Dictionary<GridEntity, Tuple<int, int>> lastPositions;
    private HashSet<GridEntity>[,] buckets; //los contenedores
    readonly public Tuple<int, int> Outside = Tuple.Create(-1, -1); //valor si estan fuera de la grilla

    readonly public GridEntity[] Empty = new GridEntity[0]; //por si no hay que devolver en una querie
    #endregion

    #region Funcines
    private void Awake()
    {
        EnsureCellTypes();

        lastPositions = new Dictionary<GridEntity, Tuple<int, int>>();
        buckets = new HashSet<GridEntity>[width, height];

        //crear hashsets
        for (int i = 0; i < width; i++)
            for (int j = 0; j < height; j++)
                buckets[i, j] = new HashSet<GridEntity>();

        var ents = RecursiveWalker(transform)
            .Select(x => x.GetComponent<GridEntity>())
            .Where(x => x != null);

        foreach (var e in ents)
        {
            e.OnMove += UpdateEntity;
            UpdateEntity(e);
        }
    }

    private void OnValidate()
    {
        width = Mathf.Max(0, width);
        height = Mathf.Max(0, height);
        EnsureCellTypes();
    }

    private void EnsureCellTypes()
    {
        if (cellTypes == null || cellTypes.Length != height)
            Array.Resize(ref cellTypes, height);

        for (int row = 0; row < height; row++)
        {
            if (cellTypes[row] == null)
                cellTypes[row] = new GridRow();

            if (cellTypes[row].cells == null || cellTypes[row].cells.Length != width)
            {
                var previousRow = cellTypes[row].cells;
                var resizedRow = new GridCellType[width];

                if (previousRow != null)
                {
                    int copyLength = Mathf.Min(previousRow.Length, width);
                    Array.Copy(previousRow, resizedRow, copyLength);
                }

                cellTypes[row].cells = resizedRow;
            }
        }
    }

    public GridCellType GetCellType(int column, int row)
    {
        if (!IsInsideGrid(Tuple.Create(column, row)))
            return GridCellType.Earth;

        EnsureCellTypes();
        return cellTypes[row].cells[column];
    }

    public GridCellType GetCellType(Vector3 position)
    {
        var cell = GetPositionInGrid(position);
        return GetCellType(cell.Item1, cell.Item2);
    }

    public bool IsCellType(Vector3 position, GridCellType type)
    {
        return GetCellType(position) == type;
    }

    public void UpdateEntity(GridEntity entity)
    {
        var lastPos = lastPositions.ContainsKey(entity) ? lastPositions[entity] : Outside;
        var currentPos = GetPositionInGrid(entity.gameObject.transform.position);

        if (lastPos.Equals(currentPos))
            return;

        if (IsInsideGrid(lastPos))
            buckets[lastPos.Item1, lastPos.Item2].Remove(entity);

        if (IsInsideGrid(currentPos))
        {
            buckets[currentPos.Item1, currentPos.Item2].Add(entity);
            lastPositions[entity] = currentPos;

        }
        else
            lastPositions.Remove(entity);

    }

    public IEnumerable<GridEntity> Query(Vector3 aabbFrom, Vector3 aabbTo, Func<Vector3, bool> filterByPosition)
    {
        var from = new Vector3(Mathf.Min(aabbFrom.x, aabbTo.x), 0, Mathf.Min(aabbFrom.z, aabbTo.z));
        var to = new Vector3(Mathf.Max(aabbFrom.x, aabbTo.x), 0, Mathf.Max(aabbFrom.z, aabbTo.z));

        var fromCoord = GetPositionInGrid(from);
        var toCoord = GetPositionInGrid(to);

        fromCoord = Tuple.Create(Utility.Clampi(fromCoord.Item1, 0, width - 1), Utility.Clampi(fromCoord.Item2, 0, height - 1));
        toCoord = Tuple.Create(Utility.Clampi(toCoord.Item1, 0, width - 1), Utility.Clampi(toCoord.Item2, 0, height - 1));

        if (!IsInsideGrid(fromCoord) && !IsInsideGrid(toCoord))
            return Empty;

        var cols = Generate(fromCoord.Item1, x => x + 1)
            .TakeWhile(x => x < width && x <= toCoord.Item1);

        var rows = Generate(fromCoord.Item2, y => y + 1)
            .TakeWhile(y => y < height && y <= toCoord.Item2);

        var cells = cols.SelectMany(
            col => rows.Select(
                row => Tuple.Create(col, row)
            )
        );

        return cells
            .SelectMany(cell => buckets[cell.Item1, cell.Item2])
            .Where(e =>
                from.x <= e.transform.position.x && e.transform.position.x <= to.x &&
                from.z <= e.transform.position.z && e.transform.position.z <= to.z
            ).Where(x => filterByPosition(x.transform.position));
    }

    public Tuple<int, int> GetPositionInGrid(Vector3 pos)
    {
        return Tuple.Create(Mathf.FloorToInt((pos.x - x) / cellWidth), Mathf.FloorToInt((pos.z - z) / cellHeight));
    }

    public bool IsInsideGrid(Tuple<int, int> position)
    {
        return 0 <= position.Item1 && position.Item1 < width && 0 <= position.Item2 && position.Item2 < height;
    }

    private void OnDestroy()
    {
        var ents = RecursiveWalker(transform).Select(x => x.GetComponent<GridEntity>()).Where(x => x != null);
        foreach (var e in ents)
            e.OnMove -= UpdateEntity;
    }
    #endregion

    #region Generators
    private static IEnumerable<Transform> RecursiveWalker(Transform parent)
    {
        foreach (Transform child in parent)
        {
            foreach (Transform grandchild in RecursiveWalker(child))
                yield return grandchild;
            yield return child;
        }
    }

    IEnumerable<T> Generate<T>(T seed, Func<T, T> mutate)
    {
        T accum = seed;
        while (true)
        {
            yield return accum;
            accum = mutate(accum);
        }
    }
    #endregion

    #region GRAPHIC REPRESENTATION
    public bool AreGizmosShutDown;
    public bool activatedGrid;
    public bool showLogs = true;
    private void OnDrawGizmos()
    {
        var rows = Generate(z, curr => curr + cellHeight)
                .Select(row => Tuple.Create(new Vector3(x, 0, row),
                                            new Vector3(x + cellWidth * width, 0, row)));

        var cols = Generate(x, curr => curr + cellWidth)
                   .Select(col => Tuple.Create(new Vector3(col, 0, z), new Vector3(col, 0, z + cellHeight * height)));

        var allLines = rows.Take(width + 1).Concat(cols.Take(height + 1));

        foreach (var elem in allLines)
        {
            Gizmos.DrawLine(elem.Item1, elem.Item2);
        }

        EnsureCellTypes();

        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                var center = new Vector3(
                    x + (column + 0.5f) * cellWidth,
                    0.05f,
                    z + (row + 0.5f) * cellHeight);

                var size = new Vector3(cellWidth * 0.9f, 0.02f, cellHeight * 0.9f);

                Gizmos.color = GetCellType(column, row) == GridCellType.Water
                    ? new Color(0.1f, 0.45f, 1f, 0.35f)
                    : new Color(0.45f, 0.25f, 0.1f, 0.25f);

                Gizmos.DrawCube(center, size);
            }
        }

        if (buckets == null || AreGizmosShutDown) return;

        var originalCol = GUI.color;
        GUI.color = Color.red;
        if (!activatedGrid)
        {
            IEnumerable<GridEntity> allElems = Enumerable.Empty<GridEntity>();
            foreach (var elem in buckets)
                allElems = allElems.Concat(elem);

            int connections = 0;
            foreach (var ent in allElems)
            {
                foreach (var neighbour in allElems.Where(x => x != ent))
                {
                    Gizmos.DrawLine(ent.transform.position, neighbour.transform.position);
                    connections++;
                }
                if (showLogs)
                    Debug.Log("tengo " + connections + " conexiones por individuo");
                connections = 0;
            }
        }
        else
        {
            int connections = 0;
            foreach (var elem in buckets)
            {
                foreach (var ent in elem)
                {
                    foreach (var n in elem.Where(x => x != ent))
                    {
                        Gizmos.DrawLine(ent.transform.position, n.transform.position);
                        connections++;
                    }
                    if (showLogs)
                        Debug.Log("tengo " + connections + " conexiones por individuo");
                    connections = 0;
                }
            }
        }

        GUI.color = originalCol;
        showLogs = false;
    }
    #endregion
}
