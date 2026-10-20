using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private IReadOnlyList<DawnPathPoint> _mousePath = Array.Empty<DawnPathPoint>();
    private int _mouseWaypoint;
    public bool HasMouseMove => this._mouseWaypoint < this._mousePath.Count;

    public bool RequestMouseMove(vec2 goal)
    {
        this.CancelMouseMove();
        if (!this.CanUseMouseNavigation() || !float.IsFinite(goal.X) || !float.IsFinite(goal.Y)
            || DawnMap.Area(goal.X) != DawnMap.Area(this.Position.X)) return false;
        string area = DawnMap.Area(this.Position.X);
        if (!DawnPathfinder.TryFindPath(new(this.Position.X, this.Position.Y), new(goal.X, goal.Y),
            point => DawnMap.Area(point.X) == area && this.CanStand(new((float)point.X, (float)point.Y)), out var path)) return false;
        this._mousePath = path;
        this._mouseWaypoint = 1;
        return true;
    }

    /// <returns>Whether the player actually moved this frame; pass it to the normal gather logic.</returns>
    public bool MoveMouse(double seconds)
    {
        var keys = Keyboard.GetState();
        if (!this.CanUseMouseNavigation() || keys.IsKeyDown(Keys.W) || keys.IsKeyDown(Keys.A)
            || keys.IsKeyDown(Keys.S) || keys.IsKeyDown(Keys.D) || keys.IsKeyDown(Keys.Up)
            || keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.Right))
        {
            this.CancelMouseMove();
            return false;
        }
        if (!this.HasMouseMove || !double.IsFinite(seconds) || seconds <= 0) return false;
        double remaining = Math.Min(seconds, .1) * 3.5;
        bool moved = false;
        while (this.HasMouseMove && remaining > 1e-7)
        {
            var target = this._mousePath[this._mouseWaypoint];
            var current = new DawnPathPoint(this.Position.X, this.Position.Y);
            double dx = target.X - current.X, dy = target.Y - current.Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < .0001) { this._mouseWaypoint++; continue; }
            double step = Math.Min(remaining, distance);
            var next = new DawnPathPoint(current.X + dx / distance * step, current.Y + dy / distance * step);
            string area = DawnMap.Area(current.X);
            // Validate the next full edge as well as this frame's step, without rerunning A*.
            if (!DawnPathfinder.IsSegmentWalkable(current, target,
                point => DawnMap.Area(point.X) == area && this.CanStand(new((float)point.X, (float)point.Y))))
            {
                this.CancelMouseMove();
                return moved;
            }
            this._facing = new((float)(dx / distance), (float)(dy / distance));
            this.SceneData.PlayerController.Entity.Data.Location = new((float)next.X, (float)next.Y);
            remaining -= step;
            moved = true;
            if (step >= distance - 1e-7) this._mouseWaypoint++;
        }
        if (!this.HasMouseMove) this.CancelMouseMove();
        return moved;
    }

    public void CancelMouseMove()
    {
        this._mousePath = Array.Empty<DawnPathPoint>();
        this._mouseWaypoint = 0;
    }

    private bool CanUseMouseNavigation() => this._overlay.Length == 0 && !this._flying && this._save.PlayerHP > 0
        && this._placingType is null && !this._linkingMode;
}
