using System.Collections.Generic;
using UnityEngine;

public static class MapObjectGridOccupancy
{
    public static bool TryGetOccupiedGridCells(
        Transform objectTransform,
        MapObjectOccupancyMode occupancyMode,
        float gridCellSize,
        out Vector2Int[] gridCells,
        Vector2Int? singleCellAnchor = null)
    {
        gridCells = null;
        if (objectTransform == null
            || gridCellSize <= 0f
            || float.IsNaN(gridCellSize)
            || float.IsInfinity(gridCellSize))
        {
            return false;
        }

        if (occupancyMode == MapObjectOccupancyMode.SingleCell)
        {
            Vector2Int cell = singleCellAnchor.HasValue
                ? singleCellAnchor.Value
                : new Vector2Int(
                    Mathf.FloorToInt(objectTransform.position.x / gridCellSize),
                    Mathf.FloorToInt(objectTransform.position.y / gridCellSize));
            gridCells = new[] { cell };
            return true;
        }

        if (occupancyMode == MapObjectOccupancyMode.ConfiguredCells)
        {
            return false;
        }

        if (!TryGetSpriteBounds(objectTransform, out Bounds occupiedBounds))
        {
            gridCells = new[]
            {
                new Vector2Int(
                    Mathf.FloorToInt(objectTransform.position.x / gridCellSize),
                    Mathf.FloorToInt(objectTransform.position.y / gridCellSize))
            };
            return true;
        }

        int minimumX = Mathf.FloorToInt(occupiedBounds.min.x / gridCellSize);
        int minimumY = Mathf.FloorToInt(occupiedBounds.min.y / gridCellSize);
        int maximumX = Mathf.CeilToInt(occupiedBounds.max.x / gridCellSize) - 1;
        int maximumY = Mathf.CeilToInt(occupiedBounds.max.y / gridCellSize) - 1;
        if (maximumX < minimumX || maximumY < minimumY)
        {
            return false;
        }

        List<Vector2Int> cells = new List<Vector2Int>();
        for (int x = minimumX; x <= maximumX; x++)
        {
            for (int y = minimumY; y <= maximumY; y++)
            {
                cells.Add(new Vector2Int(x, y));
            }
        }

        gridCells = cells.ToArray();
        return gridCells.Length > 0;
    }

    public static bool TryGetConfiguredGridCells(
        Transform objectTransform,
        float gridCellSize,
        IList<string> maskRows,
        Vector2Int gridCellOffset,
        out Vector2Int[] gridCells)
    {
        gridCells = null;
        if (objectTransform == null
            || gridCellSize <= 0f
            || float.IsNaN(gridCellSize)
            || float.IsInfinity(gridCellSize)
            || maskRows == null
            || maskRows.Count == 0)
        {
            return false;
        }

        int maskWidth = maskRows[0] != null ? maskRows[0].Length : 0;
        if (maskWidth == 0)
        {
            return false;
        }

        for (int row = 0; row < maskRows.Count; row++)
        {
            if (maskRows[row] == null || maskRows[row].Length != maskWidth)
            {
                return false;
            }
        }

        if (!TryGetSpriteBounds(objectTransform, out Bounds visualBounds)
            || visualBounds.size.x <= 0f
            || visualBounds.size.y <= 0f
            || float.IsNaN(visualBounds.min.x)
            || float.IsNaN(visualBounds.min.y)
            || float.IsNaN(visualBounds.max.x)
            || float.IsNaN(visualBounds.max.y)
            || float.IsInfinity(visualBounds.min.x)
            || float.IsInfinity(visualBounds.min.y)
            || float.IsInfinity(visualBounds.max.x)
            || float.IsInfinity(visualBounds.max.y))
        {
            return false;
        }

        int visualMinimumX = Mathf.FloorToInt(visualBounds.min.x / gridCellSize);
        int visualMinimumY = Mathf.FloorToInt(visualBounds.min.y / gridCellSize);
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int row = 0; row < maskRows.Count; row++)
        {
            for (int column = 0; column < maskWidth; column++)
            {
                if (maskRows[row][column] != '#')
                {
                    continue;
                }

                long x = (long)visualMinimumX + column + gridCellOffset.x;
                long y = (long)visualMinimumY + maskRows.Count - 1 - row
                    + gridCellOffset.y;
                if (x < int.MinValue
                    || x > int.MaxValue
                    || y < int.MinValue
                    || y > int.MaxValue)
                {
                    return false;
                }

                Vector2Int cell = new Vector2Int((int)x, (int)y);
                if (!cells.Contains(cell))
                {
                    cells.Add(cell);
                }
            }
        }

        gridCells = cells.ToArray();
        return gridCells.Length > 0;
    }

    private static bool TryGetSpriteBounds(Transform objectTransform, out Bounds bounds)
    {
        bool hasBounds = false;
        bounds = new Bounds();
        SpriteRenderer[] renderers = objectTransform.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer renderer in renderers)
        {
            if (renderer == null
                || !renderer.enabled
                || !renderer.gameObject.activeInHierarchy
                || renderer.sprite == null
                || renderer.GetComponentInParent<GroundShadow>() != null)
            {
                continue;
            }

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }
}
