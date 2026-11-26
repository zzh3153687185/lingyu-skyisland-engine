using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    internal enum DeviceVisibility { Hidden, Partial, Visible }

    internal struct DeviceVisibilityLatch
    {
        private DeviceVisibility _pending;
        private double _pendingSince;

        public DeviceVisibility Current { get; private set; }

        public void Reset(float fraction, double now)
        {
            Current = _pending = Classify(fraction, .15f, .60f);
            _pendingSince = now;
        }

        public bool Update(float fraction, double now)
        {
            float hidden = Current == DeviceVisibility.Hidden ? .20f : .10f;
            float visible = Current == DeviceVisibility.Visible ? .55f : .65f;
            var next = Classify(fraction, hidden, visible);
            if (next != _pending)
            {
                _pending = next;
                _pendingSince = now;
            }
            if (next == Current || now - _pendingSince < .20) return false;
            Current = next;
            return true;
        }

        private static DeviceVisibility Classify(float fraction, float hidden, float visible) =>
            fraction >= visible ? DeviceVisibility.Visible : fraction < hidden ? DeviceVisibility.Hidden : DeviceVisibility.Partial;
    }

    internal struct LocatorClick
    {
        private bool _pressed;

        public bool Update(bool pressed, bool released, bool overEnabledAnchor)
        {
            if (pressed) _pressed = overEnabledAnchor;
            if (!overEnabledAnchor) _pressed = false;
            if (!released) return false;
            bool activate = _pressed;
            _pressed = false;
            return activate;
        }
    }

    private string? _locatorId, _locatorName, _locatorSuffix;
    private DeviceVisibilityLatch _visibility;
    private double _markerSince, _removedSince = -1;
    private bool _reduceLocatorMotion;
    private float? _anchorY;
    private double _anchorShownSince;
    private double? _anchorFadeSince;
    private (rect Area, float Opacity, vec2 Facing, bool Enabled)? _anchorVisual;
    private float _anchorFromY, _anchorTargetY;
    private double _anchorMoveSince;
    private rect? _locatorAnchor;
    private LocatorClick _locatorClick;
    private bool _returningCamera;
    private vec2? _locatorDestination;
    private vec2 _cameraStart, _cameraTarget;
    private double _cameraSince;

    private bool DeviceRemoved => _overlay == "device" && _removedSince >= 0;
    private static double LocatorTime => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal static float LocatorMotionProgress(double elapsed, double duration, bool reduced) =>
        reduced ? 1 : (float)Math.Clamp(elapsed / duration, 0, 1);

    internal static rect? AnchorHitBounds(rect area)
    {
        float right = MathF.Min(area.Right, DawnHudLayout.DevicePanel.Left);
        return right <= area.Left ? null : new rect(area.Left, area.Top, right - area.Left, area.Height);
    }

    private void ResetLocator()
    {
        _locatorId = _locatorName = _locatorSuffix = null;
        ClearLocatorAnchor();
        _removedSince = -1;
        ReturnLocatorCamera();
    }

    private void ClearLocatorAnchor()
    {
        _locatorAnchor = null;
        _locatorDestination = null;
        _locatorClick = default;
        _anchorY = null;
        _anchorFadeSince = null;
        _anchorVisual = null;
    }

    private void ReturnLocatorCamera()
    {
        if (_reduceLocatorMotion)
        {
            SceneData.Camera.PresentationCentre = null;
            return;
        }
        if (SceneData.Camera.PresentationCentre is not vec2 current || _returningCamera) return;
        _cameraStart = current;
        _cameraSince = LocatorTime;
        _returningCamera = true;
    }

    private void UpdateLocator()
    {
        double now = LocatorTime;
        if (_locatorId is not null && _overlay == "device" && !_sim.State.Devices.ContainsKey(_locatorId))
        {
            if (_removedSince < 0)
            {
                _removedSince = now;
                ClearLocatorAnchor();
                _canvas.ClearInput();
                ReturnLocatorCamera();
            }
            else if (now - _removedSince >= 1) SetOverlay("");
        }
        if (SceneData.Camera.PresentationCentre is not null)
        {
            float t = LocatorMotionProgress(now - _cameraSince, .25, _reduceLocatorMotion);
            float eased = 1 - (1 - t) * (1 - t);
            SceneData.Camera.PresentationCentre = _returningCamera && t >= 1 ? null :
                vec2.Lerp(_cameraStart, _returningCamera ? SceneData.Camera.FollowedCentre : _cameraTarget, eased);
        }

        if (_overlay != "device") return;
        vec2 pointer = (MouseSystem.RawPosition - _canvas.Offset) / _canvas.Scale;
        bool onAnchor = _locatorAnchor is rect anchor && anchor.Contains(pointer);
        bool activate = _locatorClick.Update(MouseSystem.IsLeftClick(), MouseSystem.IsLeftReleasing(),
            onAnchor && _locatorDestination is not null);
        if (activate && _locatorDestination is vec2 target)
        {
            _cameraStart = SceneData.Camera.Centre;
            _cameraTarget = target;
            _cameraSince = now;
            _returningCamera = false;
            SceneData.Camera.PresentationCentre = _reduceLocatorMotion ? target : _cameraStart;
        }
        if ((!onAnchor && MouseSystem.IsRightClick()) || LocatorMoveRequested(GameStates.KeyInput))
            ReturnLocatorCamera();
    }

    internal static bool LocatorMoveRequested(KeyManager input)
    {
        bool PressedOrHeld(Keys key) => input.OnPress(key) || input.Hold(key);
        return PressedOrHeld(Keys.W) || PressedOrHeld(Keys.A) || PressedOrHeld(Keys.S) || PressedOrHeld(Keys.D);
    }

    private rect ProjectDeviceBounds(DawnDeviceState device)
    {
        rect world = _worldArt.DeviceBounds(device);
        vec2 start = Project(world.Left, world.Top);
        vec2 end = Project(world.Right, world.Bottom);
        return new rect(MathF.Min(start.X, end.X), MathF.Min(start.Y, end.Y),
            MathF.Abs(end.X - start.X), MathF.Abs(end.Y - start.Y));
    }

    internal static float DeviceVisibleFraction(rect bounds)
    {
        static float Overlap(rect a, rect b) =>
            MathF.Max(0, MathF.Min(a.Right, b.Right) - MathF.Max(a.Left, b.Left)) *
            MathF.Max(0, MathF.Min(a.Bottom, b.Bottom) - MathF.Max(a.Top, b.Top));
        if (bounds.Width <= 0 || bounds.Height <= 0) return 0;
        return Math.Clamp((Overlap(bounds, new rect(0, 0, 1280, 720)) - Overlap(bounds, DawnHudLayout.DevicePanel)) /
            (bounds.Width * bounds.Height), 0, 1);
    }

    internal static int DeviceOrdinal(DawnDeviceState device, IEnumerable<DawnDeviceState> devices) =>
        1 + devices.Count(other => other.TypeId == device.TypeId &&
            StringComparer.Ordinal.Compare(other.EquipmentInstanceId, device.EquipmentInstanceId) < 0);

    private void DrawDeviceLocator(DawnDeviceState device, DawnHudVisibility hud, List<rect> labelObstacles)
    {
        var bounds = ProjectDeviceBounds(device);
        float fraction = DeviceVisibleFraction(bounds);
        double now = LocatorTime;
        bool markerWasHidden = _visibility.Current == DeviceVisibility.Hidden;
        if (_locatorId != device.Id)
        {
            _locatorId = device.Id;
            _locatorName = _catalog.Devices[device.TypeId].Name;
            _locatorSuffix = "·" + DeviceOrdinal(device, _sim.State.Devices.Values);
            _visibility.Reset(fraction, now);
            _markerSince = now;
            ClearLocatorAnchor();
        }
        else if (_visibility.Update(fraction, now))
        {
            if (markerWasHidden) _markerSince = now;
            if (_visibility.Current == DeviceVisibility.Visible)
            {
                _anchorY = null;
                _locatorClick = default;
            }
        }

        _locatorAnchor = null;
        _locatorDestination = null;
        if (_visibility.Current != DeviceVisibility.Hidden && fraction > 0)
            DrawDeviceBrackets(bounds, LocatorMotionProgress(now - _markerSince, .10, _reduceLocatorMotion));
        if (_visibility.Current == DeviceVisibility.Visible)
        {
            if (_anchorVisual is not null) _anchorFadeSince ??= now;
            DrawLocatedWorldLabel(bounds, hud, labelObstacles);
            return;
        }

        var centre = bounds.GetCentre();
        float targetY = Math.Clamp(centre.Y, 62, 613);
        if (_anchorY is null)
        {
            _anchorY = _anchorFromY = _anchorTargetY = targetY;
            _anchorMoveSince = _anchorShownSince = now;
        }
        _anchorFadeSince = null;
        if (_reduceLocatorMotion || MathF.Abs(targetY - _anchorTargetY) > 4)
        {
            _anchorFromY = _anchorY.Value;
            _anchorTargetY = targetY;
            _anchorMoveSince = now;
        }
        _anchorY = _anchorFromY + (_anchorTargetY - _anchorFromY) *
            LocatorMotionProgress(now - _anchorMoveSince, .12, _reduceLocatorMotion);
        float width = Math.Clamp(UiTextWidth(_locatorName + _locatorSuffix) + 30, 76, 140);
        float reveal = LocatorMotionProgress(now - _anchorShownSince, .12, _reduceLocatorMotion);
        var area = new rect(DawnHudLayout.DevicePanel.Left - width * reveal, _anchorY.Value - 13, width, 26);
        _locatorAnchor = AnchorHitBounds(area);
        _locatorDestination = FindLocatorDestination(bounds, SceneData.Camera.Centre,
            SceneData.Camera.FollowedCentre, Position, SceneData.Camera.Scale / _canvas.Scale);
        var facing = centre.Y < 0 ? new vec2(0, -1) : centre.Y > 720 ? new vec2(0, 1) :
            new vec2(centre.X >= DawnHudLayout.DevicePanel.Left ? 1 : -1, 0);
        _anchorVisual = (area, reveal, facing, _locatorDestination is not null);
    }

    internal static vec2? FindLocatorDestination(rect bounds, vec2 current, vec2 followed, vec2 player, float pixelsPerTile)
    {
        string area = DawnMap.Area(player.X);
        bool CanCentre(vec2 point) => DawnMap.Area(point.X) == area && DawnMap.IsGround(point.X, point.Y);

        vec2 centre = bounds.GetCentre();
        vec2 destination = current + new vec2(centre.X - 582, centre.Y - Math.Clamp(centre.Y, 120, 520)) / pixelsPerTile;
        if (!CanCentre(destination))
        {
            // The follow camera can lag behind when crossing between islands.
            vec2 low = CanCentre(followed) ? followed : player;
            if (!CanCentre(low)) return null;
            vec2 high = destination;
            for (int i = 0; i < 12; i++)
            {
                vec2 mid = vec2.Lerp(low, high, .5f);
                if (CanCentre(mid)) low = mid; else high = mid;
            }
            destination = low;
        }
        vec2 delta = (destination - current) * pixelsPerTile;
        return DeviceVisibleFraction(new rect(bounds.X - delta.X, bounds.Y - delta.Y, bounds.Width, bounds.Height)) >= .65f
            ? destination : null;
    }

    private void DrawDeviceBrackets(rect bounds, float opacity)
    {
        float left = bounds.Left - 6, right = bounds.Right + 6, top = bounds.Top - 6, bottom = bounds.Bottom + 6;
        foreach (float x in new[] { left, right - 2 })
        foreach (float y in new[] { top, bottom - 2 })
        {
            float xStart = x == left ? x : x - 10, yStart = y == top ? y : y - 10;
            _canvas.Box(xStart - 1, y - 1, 14, 4, new col(10, 20, 24) * opacity);
            _canvas.Box(x - 1, yStart - 1, 4, 14, new col(10, 20, 24) * opacity);
            _canvas.Box(xStart, y, 12, 2, DawnCanvas.Jade * opacity);
            _canvas.Box(x, yStart, 2, 12, DawnCanvas.Jade * opacity);
        }
        var centre = new vec2(bounds.GetCentre().X, bounds.Bottom - 4);
        for (int i = 0; i < 28; i++)
        {
            vec2 Point(int step)
            {
                float angle = MathF.Tau * step / 28;
                return centre + new vec2(MathF.Cos(angle) * (bounds.Width + 16) * .5f, MathF.Sin(angle) * 9);
            }
            _canvas.Stroke(Point(i), Point(i + 1), 2, DawnCanvas.Jade * (opacity * .7f));
        }
    }

    private string FittedLocatorName(float width, float size = 1) =>
        FitUiText(_locatorName ?? "", width - UiTextWidth(_locatorSuffix ?? "", size), size) + _locatorSuffix;

    private void DrawLocatedWorldLabel(rect bounds, DawnHudVisibility hud, List<rect> labelObstacles)
    {
        float width = Math.Clamp(UiTextWidth(_locatorName + _locatorSuffix) + 16, 24, 300);
        float x = Math.Clamp(bounds.GetCentre().X - width * .5f, 0, DawnHudLayout.DevicePanel.Left - width);
        float top = bounds.Top - 36;
        foreach (float y in new[] { top, top - 22, bounds.Bottom + 14 })
        {
            rect area = new(x, y, width, 22);
            if (!DawnHudLayout.DeviceLabelAvoidsHud(x + 4, y + 2, width - 8, hud, 28) ||
                labelObstacles.Any(obstacle => obstacle.Left < area.Right && obstacle.Right > area.Left &&
                    obstacle.Top < area.Bottom && obstacle.Bottom > area.Top)) continue;
            _canvas.Box(x, y, width, 22, DawnCanvas.Jade);
            _canvas.Box(x + 1, y + 1, width - 2, 20, new col(19, 35, 42, 245));
            _canvas.Text(FittedLocatorName(width - 16), x + 8, y + 3);
            float pointerX = Math.Clamp(bounds.GetCentre().X, x + 4, x + width - 4);
            bool below = y > bounds.Bottom;
            for (int i = 0; i < 4; i++)
                _canvas.Box(pointerX - (4 - i), below ? y - i - 1 : y + 22 + i, (4 - i) * 2, 1, DawnCanvas.Jade);
            return;
        }
    }

    private void DrawLocatorAnchor()
    {
        if (_anchorVisual is not { } visual) return;
        var (area, opacity, facing, enabled) = visual;
        if (_anchorFadeSince is double fadeSince)
        {
            opacity *= 1 - LocatorMotionProgress(LocatorTime - fadeSince, .08, _reduceLocatorMotion);
            if (opacity <= 0) { _anchorVisual = null; return; }
        }
        if (opacity <= 0) return;
        var pointer = (MouseSystem.RawPosition - _canvas.Offset) / _canvas.Scale;
        bool hovered = enabled && _locatorAnchor is rect hit && hit.Contains(pointer);
        _canvas.Box(area.X, area.Y, area.Width, area.Height, DawnCanvas.Jade * opacity);
        _canvas.Box(area.X + 2, area.Y + 2, area.Width - 2, area.Height - 4,
            (hovered ? new col(47, 91, 84) : new col(19, 35, 42)) * opacity);
        _canvas.Text(FittedLocatorName(area.Width - 30), area.X + 6, area.Y + 5, color: DawnCanvas.Ink * opacity);
        var arrowCentre = new vec2(area.Right - 12, area.GetCentre().Y);
        var cross = new vec2(-facing.Y, facing.X);
        var arrowColour = (enabled ? DawnCanvas.Jade : DawnCanvas.Muted * .5f) * opacity;
        for (int i = 0; i < 5; i++)
        {
            var row = arrowCentre + facing * (i - 2);
            var offset = cross * (4 - i);
            _canvas.Stroke(row - offset, row + offset + cross, 1, arrowColour);
        }
        if (_locatorAnchor is rect inputArea)
            _canvas.HitArea(inputArea.X, inputArea.Y, inputArea.Width, inputArea.Height, () => {});
    }
}