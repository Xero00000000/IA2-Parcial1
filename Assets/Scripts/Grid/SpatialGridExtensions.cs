using UnityEngine;

public static class SpatialGridExtensions
{
    public static bool IsWater(this SpatialGrid grid, Vector3 position)
    {
        return grid != null && grid.IsCellType(position, SpatialGrid.GridCellType.Water);
    }

    public static bool IsEarth(this SpatialGrid grid, Vector3 position)
    {
        return grid != null && grid.IsCellType(position, SpatialGrid.GridCellType.Earth);
    }
}
