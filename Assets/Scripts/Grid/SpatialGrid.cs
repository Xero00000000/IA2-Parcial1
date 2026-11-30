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
    public class GridRow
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

    [Header("Terrain")]
    [SerializeField] private GridRow[] terrain;

    [Header("Animal congestion")]
    [SerializeField] private int congestedAnimalCount = 5;

    private readonly Dictionary<GridEntity, Tuple<int, int>> lastPositions =
        new Dictionary<GridEntity, Tuple<int, int>>();

    private HashSet<GridEntity>[,] buckets;

    public readonly Tuple<int, int> Outside = Tuple.Create(-1, -1);
    public readonly GridEntity[] Empty = Array.Empty<GridEntity>();

    private void Awake()
    {
        EnsureTerrain();

        buckets = new HashSet<GridEntity>[width, height];

        for (int column = 0; column < width; column++)
            for (int row = 0; row < height; row++)
                buckets[column, row] = new HashSet<GridEntity>();

        foreach (var entity in RecursiveWalker(transform)
                     .Select(child => child.GetComponent<GridEntity>())
                     .Where(entity => entity != null))
        {
            Register(entity);
        }
    }

    private readonly HashSet<GridEntity> registered = new HashSet<GridEntity>();

    public void Register(GridEntity entity)
    {
        if (entity == null || buckets == null || !registered.Add(entity))
            return;

        entity.OnMove += UpdateEntity;
        UpdateEntity(entity);
    }

    public void Unregister(GridEntity entity)
    {
        if (entity == null || !registered.Remove(entity))
            return;

        entity.OnMove -= UpdateEntity;

        if (lastPositions.TryGetValue(entity, out var cell))
        {
            if (IsInsideGrid(cell))
                buckets[cell.Item1, cell.Item2].Remove(entity);

            lastPositions.Remove(entity);
        }
    }

    private void OnValidate()
    {
        width = Mathf.Max(0, width);
        height = Mathf.Max(0, height);
        congestedAnimalCount = Mathf.Max(1, congestedAnimalCount);
        EnsureTerrain();
    }

    private void EnsureTerrain()
    {
        if (terrain == null || terrain.Length != height)
            Array.Resize(ref terrain, height);

        for (int row = 0; row < height; row++)
        {
            if (terrain[row] == null)
                terrain[row] = new GridRow();

            if (terrain[row].cells == null || terrain[row].cells.Length != width)
            {
                var resized = new CellType[width];

                if (terrain[row].cells != null)
                    Array.Copy(
                        terrain[row].cells,
                        resized,
                        Mathf.Min(terrain[row].cells.Length, width));

                terrain[row].cells = resized;
            }
        }
    }

    public CellType GetCellType(int column, int row)
    {
        if (!IsInsideGrid(column, row))
            throw new ArgumentOutOfRangeException(nameof(row), "Cell is outside the grid.");

        EnsureTerrain();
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
        return new Vector3(
            x + (column + 0.5f) * cellWidth,
            y,
            z + (row + 0.5f) * cellHeight);
    }

    public bool IsInsideGrid(int column, int row)
    {
        return column >= 0 && column < width && row >= 0 && row < height;
    }

    public bool IsInsideGrid(Tuple<int, int> position)
    {
        return position != null &&
               IsInsideGrid(position.Item1, position.Item2);
    }

    public void UpdateEntity(GridEntity entity)
    {
        if (entity == null || buckets == null)
            return;

        Vector2Int current = GetCellCoordinates(entity.transform.position);

        Vector2Int previous = lastPositions.TryGetValue(entity, out var saved)
            ? new Vector2Int(saved.Item1, saved.Item2)
            : new Vector2Int(Outside.Item1, Outside.Item2);

        if (previous.x == current.x && previous.y == current.y)
            return;

        if (IsInsideGrid(previous.x, previous.y))
            buckets[previous.x, previous.y].Remove(entity);

        if (IsInsideGrid(current.x, current.y))
        {
            buckets[current.x, current.y].Add(entity);
            lastPositions[entity] = Tuple.Create(current.x, current.y);
        }
        else
        {
            lastPositions.Remove(entity);
        }
    }

    public IEnumerable<GridEntity> GetEntitiesInCell(int column, int row)
    {
        if (buckets == null || !IsInsideGrid(column, row))
            return Enumerable.Empty<GridEntity>();

        return buckets[column, row].Where(entity => entity != null);
    }

    public bool IsCellCongested(int column, int row, GridEntity ignore = null)
    {
        if (buckets == null || !IsInsideGrid(column, row))
            return true;

        int animalCount = buckets[column, row]
            .Count(entity =>
                entity != null &&
                entity != ignore &&
                entity is IGridAnimal);

        return animalCount >= congestedAnimalCount;
    }

    public bool IsCellCongested(Vector3 worldPosition, GridEntity ignore = null)
    {
        Vector2Int cell = GetCellCoordinates(worldPosition);
        return IsCellCongested(cell.x, cell.y, ignore);
    }

    public IEnumerable<GridEntity> Query(
        Vector3 aabbFrom,
        Vector3 aabbTo,
        Func<Vector3, bool> filterByPosition)
    {
        if (buckets == null ||
            width <= 0 ||
            height <= 0 ||
            cellWidth <= 0f ||
            cellHeight <= 0f)
        {
            return Empty;
        }

        float minX = Mathf.Min(aabbFrom.x, aabbTo.x);
        float maxX = Mathf.Max(aabbFrom.x, aabbTo.x);
        float minZ = Mathf.Min(aabbFrom.z, aabbTo.z);
        float maxZ = Mathf.Max(aabbFrom.z, aabbTo.z);

        int minColumn = Mathf.Max(0, Mathf.FloorToInt((minX - x) / cellWidth));
        int maxColumn = Mathf.Min(width - 1, Mathf.FloorToInt((maxX - x) / cellWidth));
        int minRow = Mathf.Max(0, Mathf.FloorToInt((minZ - z) / cellHeight));
        int maxRow = Mathf.Min(height - 1, Mathf.FloorToInt((maxZ - z) / cellHeight));

        if (minColumn > maxColumn || minRow > maxRow)
            return Empty;

        var candidates = Enumerable.Range(minColumn, maxColumn - minColumn + 1)
            .SelectMany(column => Enumerable.Range(minRow, maxRow - minRow + 1)
                .SelectMany(row => buckets[column, row]));

        return candidates
            .Where(entity => entity != null)
            .Where(entity =>
            {
                Vector3 position = entity.transform.position;
                return position.x >= minX && position.x <= maxX &&
                       position.z >= minZ && position.z <= maxZ;
            })
            .Where(entity =>
                filterByPosition == null ||
                filterByPosition(entity.transform.position))
            .Distinct();
    }

    public Tuple<int, int> GetPositionInGrid(Vector3 position)
    {
        Vector2Int cell = GetCellCoordinates(position);
        return Tuple.Create(cell.x, cell.y);
    }

    public bool IsInsideGrid(Vector2Int position)
    {
        return IsInsideGrid(position.x, position.y);
    }

    public bool IsCellOccupied(int column, int row, GridEntity ignore = null)
    {
        if (buckets == null || !IsInsideGrid(Tuple.Create(column, row)))
            return true;

        return buckets[column, row]
            .Any(entity => entity != null && entity != ignore);
    }

    private void OnDestroy()
    {
        foreach (var entity in registered.Where(entity => entity != null))
            entity.OnMove -= UpdateEntity;

        registered.Clear();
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
            Gizmos.DrawLine(
                new Vector3(x, 0f, worldZ),
                new Vector3(x + width * cellWidth, 0f, worldZ));
        }

        for (int column = 0; column <= width; column++)
        {
            float worldX = x + column * cellWidth;
            Gizmos.DrawLine(
                new Vector3(worldX, 0f, z),
                new Vector3(worldX, 0f, z + height * cellHeight));
        }

        EnsureTerrain();

        for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
            {
                Gizmos.color = GetCellType(column, row) == CellType.Water
                    ? new Color(0.1f, 0.45f, 1f, 0.35f)
                    : new Color(0.45f, 0.25f, 0.1f, 0.25f);

                Gizmos.DrawCube(
                    GetCellCenter(column, row, 0.05f),
                    new Vector3(
                        cellWidth * 0.9f,
                        0.02f,
                        cellHeight * 0.9f));
            }
    }

    public bool AreGizmosShutDown;
    public bool activatedGrid;
    public bool showLogs = true;
}
