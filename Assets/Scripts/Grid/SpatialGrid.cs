using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SpatialGrid : MonoBehaviour
{
    public enum CellType
    {
        Earth,
        Water
    }

    [Serializable]
    public class CellRow
    {
        public CellType[] cells = Array.Empty<CellType>();
    }

    [Header("Grid bounds")]
    public int width;
    public int height;
    public float x;
    public float z;
    public float cellWidth = 1f;
    public float cellHeight = 1f;

    [Header("Terrain (one row per Z coordinate)")]
    [SerializeField] private CellRow[] terrain;

    private Dictionary<GridEntity, Vector2Int> lastPositions;
    private HashSet<GridEntity>[,] buckets;
    public readonly Tuple<int, int> Outside = Tuple.Create(-1, -1);
    public readonly GridEntity[] Empty = Array.Empty<GridEntity>();

    private void Awake()
    {
        ResizeTerrain();
        lastPositions = new Dictionary<GridEntity, Vector2Int>();
        buckets = new HashSet<GridEntity>[width, height];

        for (int col = 0; col < width; col++)
            for (int row = 0; row < height; row++)
                buckets[col, row] = new HashSet<GridEntity>();

        foreach (var entity in RecursiveWalker(transform)
                     .Select(child => child.GetComponent<GridEntity>())
                     .Where(entity => entity != null))
        {
            entity.OnMove += UpdateEntity;
            UpdateEntity(entity);
        }
    }

    private void OnValidate()
    {
        width = Mathf.Max(0, width);
        height = Mathf.Max(0, height);
        ResizeTerrain();
    }

    private void ResizeTerrain()
    {
        if (terrain == null || terrain.Length != height)
            Array.Resize(ref terrain, height);

        for (int row = 0; row < height; row++)
        {
            if (terrain[row] == null)
                terrain[row] = new CellRow();

            if (terrain[row].cells == null || terrain[row].cells.Length != width)
            {
                var resized = new CellType[width];
                if (terrain[row].cells != null)
                    Array.Copy(terrain[row].cells, resized, Mathf.Min(width, terrain[row].cells.Length));
                terrain[row].cells = resized;
            }
        }
    }

    public CellType GetCellType(int column, int row)
    {
        if (!IsInsideGrid(column, row))
            throw new ArgumentOutOfRangeException("Cell is outside the grid.");
        ResizeTerrain();
        return terrain[row].cells[column];
    }

    public CellType GetCellType(Vector3 worldPosition)
    {
        Vector2Int cell = GetCellCoordinates(worldPosition);
        return GetCellType(cell.x, cell.y);
    }

    public bool IsCellType(int column, int row, CellType type)
    {
        return IsInsideGrid(column, row) && GetCellType(column, row) == type;
    }

    public bool IsCellType(Vector3 worldPosition, CellType type)
    {
        Vector2Int cell = GetCellCoordinates(worldPosition);
        return IsCellType(cell.x, cell.y, type);
    }

    public bool IsCellOccupied(int column, int row, GridEntity ignore = null)
    {
        if (buckets == null || !IsInsideGrid(Tuple.Create(column, row)))
            return true;

        return buckets[column, row]
            .Any(entity => entity != null && entity != ignore);
    }

    public Vector2Int GetCellCoordinates(Vector3 worldPosition)
    {
        if (cellWidth <= 0f || cellHeight <= 0f)
            return new Vector2Int(-1, -1);
        return new Vector2Int(
            Mathf.FloorToInt((worldPosition.x - x) / cellWidth),
            Mathf.FloorToInt((worldPosition.z - z) / cellHeight));
    }

    public Vector3 GetCellCenter(int column, int row, float y = 0f)
    {
        return new Vector3(x + (column + 0.5f) * cellWidth, y,
            z + (row + 0.5f) * cellHeight);
    }

    public bool IsInsideGrid(int column, int row)
    {
        return column >= 0 && column < width && row >= 0 && row < height;
    }

    public bool IsInsideGrid(Tuple<int, int> position)
    {
        return position != null && IsInsideGrid(position.Item1, position.Item2);
    }

    public void UpdateEntity(GridEntity entity)
    {
        if (entity == null || buckets == null)
            return;

        Vector2Int current = GetCellCoordinates(entity.transform.position);
        Vector2Int previous = lastPositions.TryGetValue(entity, out var saved) ? saved : new Vector2Int(-1, -1);
        if (current == previous)
            return;

        if (IsInsideGrid(previous.x, previous.y))
            buckets[previous.x, previous.y].Remove(entity);

        if (IsInsideGrid(current.x, current.y))
        {
            buckets[current.x, current.y].Add(entity);
            lastPositions[entity] = current;
        }
        else
        {
            lastPositions.Remove(entity);
        }
    }

    public IEnumerable<GridEntity> Query(Vector3 aabbFrom, Vector3 aabbTo, Func<Vector3, bool> filterByPosition)
    {
        if (buckets == null || width <= 0 || height <= 0 || cellWidth <= 0f || cellHeight <= 0f)
            return Empty;

        float minX = Mathf.Min(aabbFrom.x, aabbTo.x);
        float maxX = Mathf.Max(aabbFrom.x, aabbTo.x);
        float minZ = Mathf.Min(aabbFrom.z, aabbTo.z);
        float maxZ = Mathf.Max(aabbFrom.z, aabbTo.z);

        int minCol = Mathf.Max(0, Mathf.FloorToInt((minX - x) / cellWidth));
        int maxCol = Mathf.Min(width - 1, Mathf.FloorToInt((maxX - x) / cellWidth));
        int minRow = Mathf.Max(0, Mathf.FloorToInt((minZ - z) / cellHeight));
        int maxRow = Mathf.Min(height - 1, Mathf.FloorToInt((maxZ - z) / cellHeight));

        if (minCol > maxCol || minRow > maxRow)
            return Empty;

        var candidates = Enumerable.Range(minCol, maxCol - minCol + 1)
            .SelectMany(col => Enumerable.Range(minRow, maxRow - minRow + 1)
                .SelectMany(row => buckets[col, row]));

        return candidates
            .Where(entity => entity != null)
            .Where(entity =>
            {
                Vector3 position = entity.transform.position;
                return position.x >= minX && position.x <= maxX &&
                       position.z >= minZ && position.z <= maxZ;
            })
            .Where(entity => filterByPosition == null || filterByPosition(entity.transform.position))
            .Distinct();
    }

    private void OnDestroy()
    {
        foreach (var entity in RecursiveWalker(transform)
                     .Select(child => child.GetComponent<GridEntity>())
                     .Where(entity => entity != null))
            entity.OnMove -= UpdateEntity;
    }

    private static IEnumerable<Transform> RecursiveWalker(Transform parent)
    {
        foreach (Transform child in parent)
        {
            foreach (Transform descendant in RecursiveWalker(child))
                yield return descendant;
            yield return child;
        }
    }

    private void OnDrawGizmos()
    {
        if (cellWidth <= 0f || cellHeight <= 0f)
            return;

        for (int row = 0; row <= height; row++)
        {
            float worldZ = z + row * cellHeight;
            Gizmos.DrawLine(new Vector3(x, 0, worldZ), new Vector3(x + width * cellWidth, 0, worldZ));
        }
        for (int col = 0; col <= width; col++)
        {
            float worldX = x + col * cellWidth;
            Gizmos.DrawLine(new Vector3(worldX, 0, z), new Vector3(worldX, 0, z + height * cellHeight));
        }

        ResizeTerrain();
        for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
            {
                Gizmos.color = GetCellType(col, row) == CellType.Water
                    ? new Color(0.1f, 0.45f, 1f, 0.35f)
                    : new Color(0.45f, 0.25f, 0.1f, 0.25f);
                Gizmos.DrawCube(GetCellCenter(col, row, 0.05f),
                    new Vector3(cellWidth * 0.9f, 0.02f, cellHeight * 0.9f));
            }

        if (buckets == null || AreGizmosShutDown)
            return;

        foreach (var cell in buckets)
            foreach (var entity in cell)
                foreach (var neighbour in cell.Where(other => other != entity))
                    Gizmos.DrawLine(entity.transform.position, neighbour.transform.position);
    }

    public bool AreGizmosShutDown;
    public bool activatedGrid;
    public bool showLogs = true;
}
