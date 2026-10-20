using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime.State;

public sealed record DawnLinkFootprint(string Id, int X, int Y, int Width, int Height)
{
    public DawnPathPoint Input => new(X, Y + Height * .5);
    public DawnPathPoint Output => new(X + Width, Y + Height * .5);
}

/// <summary>Four-neighbour ground routing between actual device ports, without graphics or inventory mutation.</summary>
public static class DawnLinkPathfinder
{
    private readonly record struct Cell(int X, int Y)
    {
        public DawnPathPoint Centre => new(X + .5, Y + .5);
    }

    public static bool TryFindPath(DawnLinkFootprint source, DawnLinkFootprint target,
        IReadOnlyCollection<DawnLinkFootprint> devices, Func<DawnPathPoint, bool> canUseGround,
        out IReadOnlyList<DawnPathPoint> path, int maximumExpandedNodes = 8000)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(canUseGround);
        path = Array.Empty<DawnPathPoint>();
        if (source is null || target is null || source.Id == target.Id || maximumExpandedNodes <= 0
            || !devices.Contains(source) || !devices.Contains(target) || devices.Any(d => !Valid(d))) return false;
        bool Clear(DawnPathPoint p) => canUseGround(p) && !devices.Any(d =>
            p.X > d.X + 1e-9 && p.X < d.X + d.Width - 1e-9
            && p.Y > d.Y + 1e-9 && p.Y < d.Y + d.Height - 1e-9);
        var output = source.Output;
        var input = target.Input;
        if (!Clear(output) || !Clear(input)) return false;
        // Facing devices may share a port on their touching boundaries. There is
        // no ground cell between them; entering either footprint is unnecessary.
        if (output == input) { path = new[] { output }; return true; }
        var start = new Cell(source.X + source.Width, (int)Math.Floor(output.Y));
        var end = new Cell(target.X - 1, (int)Math.Floor(input.Y));
        if (!Clear(start.Centre) || !Clear(end.Centre)
            || !DawnPathfinder.IsSegmentWalkable(output, start.Centre, Clear)
            || !DawnPathfinder.IsSegmentWalkable(end.Centre, input, Clear)) return false;
        var queue = new Queue<Cell>();
        var parents = new Dictionary<Cell, Cell> { [start] = start };
        queue.Enqueue(start);
        int expanded = 0;
        while (queue.TryDequeue(out var current))
        {
            if (++expanded > maximumExpandedNodes) return false;
            if (current == end)
            {
                var result = new List<DawnPathPoint> { input };
                for (var cell = end; ; cell = parents[cell])
                {
                    result.Add(cell.Centre);
                    if (cell == start) break;
                }
                result.Add(output);
                result.Reverse();
                path = result;
                return true;
            }
            foreach (var delta in new[] { (X: 1, Y: 0), (X: -1, Y: 0), (X: 0, Y: 1), (X: 0, Y: -1) })
            {
                var next = new Cell(current.X + delta.X, current.Y + delta.Y);
                if (parents.ContainsKey(next) || !Clear(next.Centre)
                    || !DawnPathfinder.IsSegmentWalkable(current.Centre, next.Centre, Clear)) continue;
                parents.Add(next, current);
                queue.Enqueue(next);
            }
        }
        return false;
    }

    private static bool Valid(DawnLinkFootprint d) => d is not null && !string.IsNullOrWhiteSpace(d.Id)
        && Math.Abs((long)d.X) < 1_000_000 && Math.Abs((long)d.Y) < 1_000_000
        && d.Width is > 0 and <= 64 && d.Height is > 0 and <= 64;
}
