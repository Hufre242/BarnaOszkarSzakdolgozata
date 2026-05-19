using System.Collections.Generic;
using UnityEngine;

public static class Pathfinding
{
    // Get reachable cells using actual pathfinding (not just hex distance)
    public static List<HexCell> GetReachableCells(HexCell startCell, int maxRange)
    {
        var reachable = new List<HexCell>();
        if (startCell == null || maxRange <= 0) return reachable;

        // Use BFS to find all actually reachable cells within range
        var queue = new Queue<(HexCell cell, int distance)>();
        var visited = new HashSet<HexCell>();
        
        queue.Enqueue((startCell, 0));
        visited.Add(startCell);

        while (queue.Count > 0)
        {
            var (current, distance) = queue.Dequeue();
            
            if (distance > 0) // Don't add the starting cell
            {
                reachable.Add(current);
            }
            
            if (distance >= maxRange) continue; // Don't go beyond max range
            
            // Check all neighbors
            for (int i = 0; i < 6; i++)
            {
                var neighbor = current.neighbors[i];
                if (neighbor == null) continue;
                if (visited.Contains(neighbor)) continue;
                if (neighbor.terrainType == HexCell.TerrainType.Water || neighbor.terrainType == HexCell.TerrainType.Mountain) continue;
                
                // Allow movement to all passable terrain (including unexplored areas for exploration)
                visited.Add(neighbor);
                queue.Enqueue((neighbor, distance + 1));
            }
        }

        return reachable;
    }

    // Hex distance calculation (same as in HexCellClickHandler)
    public static int HexDistance(Vector3Int a, Vector3Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        int dz = Mathf.Abs(a.z - b.z);
        return (dx + dy + dz) / 2;
    }

    // Compute predecessor map (cameFrom) with BFS up to maxRange from start
    public static System.Collections.Generic.Dictionary<HexCell, HexCell> ComputePredecessors(HexCell startCell, int maxRange)
    {
        var cameFrom = new System.Collections.Generic.Dictionary<HexCell, HexCell>();
        if (startCell == null || maxRange <= 0) return cameFrom;

        var visited = new System.Collections.Generic.HashSet<HexCell>();
        var queue = new System.Collections.Generic.Queue<(HexCell cell, int distance)>();
        visited.Add(startCell);
        queue.Enqueue((startCell, 0));

        while (queue.Count > 0)
        {
            var (cell, dist) = queue.Dequeue();
            if (dist == maxRange) continue;

            for (int i = 0; i < 6; i++)
            {
                HexCell neighbor = cell.neighbors[i];
                if (neighbor == null) continue;
                if (neighbor.terrainType == HexCell.TerrainType.Water || neighbor.terrainType == HexCell.TerrainType.Mountain) continue;
                if (visited.Contains(neighbor)) continue;
                
                // Allow movement to all passable terrain (including unexplored areas for exploration)
                visited.Add(neighbor);
                cameFrom[neighbor] = cell;
                queue.Enqueue((neighbor, dist + 1));
            }
        }

        return cameFrom;
    }

    // Reconstruct a path using a predecessor map; returns empty list if goal unreachable
    public static System.Collections.Generic.List<HexCell> ReconstructPath(System.Collections.Generic.Dictionary<HexCell, HexCell> cameFrom, HexCell start, HexCell goal)
    {
        var path = new System.Collections.Generic.List<HexCell>();
        if (start == null || goal == null) return path;
        if (start == goal) { path.Add(start); return path; }
        if (!cameFrom.ContainsKey(goal)) return path;

        var cur = goal;
        path.Add(cur);
        while (cur != start)
        {
            cur = cameFrom[cur];
            path.Add(cur);
            if (!cameFrom.ContainsKey(cur) && cur != start) { path.Clear(); return path; }
        }
        path.Reverse();
        return path;
    }

    // Optimized A* pathfinding algorithm for optimal shortest paths
    public static List<HexCell> FindPath(HexCell start, HexCell goal)
    {
        var path = new List<HexCell>();
        if (start == null || goal == null) return path;
        if (start == goal) { path.Add(start); return path; }

        // Early exit if goal is too far (performance optimization)
        int directDistance = HexDistance(start.gridPosition, goal.gridPosition);
        if (directDistance > 50) return path; // Limit search radius

        // A* algorithm with optimized data structures
        var openSet = new List<HexCell> { start };
        var closedSet = new HashSet<HexCell>();
        var cameFrom = new Dictionary<HexCell, HexCell>();
        var gScore = new Dictionary<HexCell, float> { { start, 0 } };
        var fScore = new Dictionary<HexCell, float> { { start, directDistance } };

        while (openSet.Count > 0)
        {
            // Find node with lowest fScore (optimized search)
            int bestIndex = 0;
            float bestF = fScore.ContainsKey(openSet[0]) ? fScore[openSet[0]] : float.MaxValue;
            for (int i = 1; i < openSet.Count; i++)
            {
                float f = fScore.ContainsKey(openSet[i]) ? fScore[openSet[i]] : float.MaxValue;
                if (f < bestF)
                {
                    bestF = f;
                    bestIndex = i;
                }
            }

            HexCell current = openSet[bestIndex];
            openSet.RemoveAt(bestIndex);
            closedSet.Add(current);

            if (current == goal)
            {
                // Reconstruct path
                var cur = goal;
                path.Add(cur);
                while (cameFrom.ContainsKey(cur))
                {
                    cur = cameFrom[cur];
                    path.Add(cur);
                }
                path.Reverse();
                return path;
            }

            // Check all neighbors
            for (int i = 0; i < 6; i++)
            {
                var neighbor = current.neighbors[i];
                if (neighbor == null) continue;
                if (neighbor.terrainType == HexCell.TerrainType.Water || neighbor.terrainType == HexCell.TerrainType.Mountain) continue;
                if (closedSet.Contains(neighbor)) continue;

                // Allow movement to all passable terrain (including unexplored areas for exploration)
                float tentativeGScore = gScore[current] + 1;

                if (!gScore.ContainsKey(neighbor) || tentativeGScore < gScore[neighbor])
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeGScore;
                    fScore[neighbor] = tentativeGScore + HexDistance(neighbor.gridPosition, goal.gridPosition);

                    if (!openSet.Contains(neighbor))
                    {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        return path; // No path found
    }
}


