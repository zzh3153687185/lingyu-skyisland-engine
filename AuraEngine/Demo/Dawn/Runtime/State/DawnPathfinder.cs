using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

public readonly record struct DawnPathPoint(double X, double Y);

/// <summary>A bounded, deterministic eight-neighbour A* over tile centres, without graphics.</summary>
public static class DawnPathfinder
{
    private readonly record struct Cell(int X, int Y)
    {
        public DawnPathPoint Centre => new(this.X + .5, this.Y + .5);
    }

    public static bool TryFindPath(DawnPathPoint start, DawnPathPoint goal,
        Func<DawnPathPoint, bool> canStand, out IReadOnlyList<DawnPathPoint> path,
        int maximumExpandedNodes = 8192)
    {
        ArgumentNullException.ThrowIfNull(canStand);
        path = Array.Empty<DawnPathPoint>();
        if (maximumExpandedNodes <= 0 || !Finite(start) || !Finite(goal)
            || Math.Abs(start.X) > 1_000_000 || Math.Abs(start.Y) > 1_000_000
            || Math.Abs(goal.X) > 1_000_000 || Math.Abs(goal.Y) > 1_000_000
            || !canStand(start) || !canStand(goal)) return false;
        if (Distance(start, goal) < .0001)
        {
            path = new[] { start, goal };
            return true;
        }

        // Connecting the real coordinates to neighbouring cell centres handles integer spawns
        // and fractional clicks without snapping the player onto a wall or building margin.
        var starts = Connections(start, canStand).ToArray();
        var goals = Connections(goal, canStand).ToDictionary(c => c, c => Distance(c.Centre, goal));
        if (starts.Length == 0 || goals.Count == 0) return false;
        var queue = new PriorityQueue<(Cell Cell, double Cost), (double Score, long Sequence)>();
        var costs = new Dictionary<Cell, double>();
        var parents = new Dictionary<Cell, Cell>();
        var visited = new HashSet<Cell>();
        long sequence = 0;
        foreach (var cell in starts)
        {
            double cost = Distance(start, cell.Centre);
            costs[cell] = cost;
            queue.Enqueue((cell, cost), (cost + Distance(cell.Centre, goal), sequence++));
        }
        Cell? best = null;
        double bestCost = double.PositiveInfinity;
        int expanded = 0;
        while (queue.TryDequeue(out var entry, out var priority))
        {
            if (priority.Score >= bestCost) break;
            var cell = entry.Cell;
            if (!costs.TryGetValue(cell, out double known) || entry.Cost > known + 1e-9 || !visited.Add(cell)) continue;
            if (++expanded > maximumExpandedNodes) return false;
            if (goals.TryGetValue(cell, out double tail) && known + tail < bestCost)
            {
                best = cell;
                bestCost = known + tail;
            }
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var next = new Cell(cell.X + dx, cell.Y + dy);
                    if (visited.Contains(next) || !canStand(next.Centre)) continue;
                    if (dx != 0 && dy != 0
                        && (!canStand(new Cell(cell.X + dx, cell.Y).Centre) || !canStand(new Cell(cell.X, cell.Y + dy).Centre))) continue;
                    if (!IsSegmentWalkable(cell.Centre, next.Centre, canStand)) continue;
                    double candidate = known + (dx != 0 && dy != 0 ? Math.Sqrt(2) : 1);
                    if (costs.TryGetValue(next, out double old) && candidate >= old - 1e-9) continue;
                    costs[next] = candidate;
                    parents[next] = cell;
                    queue.Enqueue((next, candidate), (candidate + Distance(next.Centre, goal), sequence++));
                }
        }
        if (best is not { } end) return false;
        var result = new List<DawnPathPoint> { goal };
        for (var cell = end; ; cell = parents[cell])
        {
            result.Add(cell.Centre);
            if (!parents.ContainsKey(cell)) break;
        }
        result.Add(start);
        result.Reverse();
        path = result;
        return true;
    }

    /// <summary>Also used while following a path, so a newly placed obstacle cancels movement.</summary>
    public static bool IsSegmentWalkable(DawnPathPoint from, DawnPathPoint to, Func<DawnPathPoint, bool> canStand)
    {
        ArgumentNullException.ThrowIfNull(canStand);
        if (!Finite(from) || !Finite(to) || !canStand(from) || !canStand(to)) return false;
        double length = Distance(from, to);
        if (length > 2) return false; // Callers validate short path edges, never an unbounded ray.
        int steps = Math.Max(1, (int)Math.Ceiling(length / .125));
        var previous = from;
        for (int i = 1; i <= steps; i++)
        {
            double fraction = (double)i / steps;
            var current = new DawnPathPoint(from.X + (to.X - from.X) * fraction, from.Y + (to.Y - from.Y) * fraction);
            if (!canStand(current)
                || !canStand(new(current.X, previous.Y)) || !canStand(new(previous.X, current.Y))) return false;
            previous = current;
        }
        return true;
    }

    private static IEnumerable<Cell> Connections(DawnPathPoint point, Func<DawnPathPoint, bool> canStand)
    {
        int x = (int)Math.Floor(point.X - .5), y = (int)Math.Floor(point.Y - .5);
        for (int dy = 0; dy <= 1; dy++)
            for (int dx = 0; dx <= 1; dx++)
            {
                var cell = new Cell(x + dx, y + dy);
                if (canStand(cell.Centre) && IsSegmentWalkable(point, cell.Centre, canStand)) yield return cell;
            }
    }

    private static bool Finite(DawnPathPoint point) => double.IsFinite(point.X) && double.IsFinite(point.Y);
    private static double Distance(DawnPathPoint a, DawnPathPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
