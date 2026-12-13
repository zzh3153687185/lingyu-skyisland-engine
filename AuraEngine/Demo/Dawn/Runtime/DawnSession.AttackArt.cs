using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private void DrawPlayerAttack()
    {
        var pose = DawnAttackMotion.Sample(_attackDirection, _attackVisual, ArmedAttack);
        float scale = SceneData.Camera.Scale / _canvas.Scale;
        var blade = pose.WeaponTip - pose.Hand;
        float angle = MathF.Atan2(blade.Y, blade.X);
        float radius = ArmedAttack ? .94f : .52f;
        for (int i = 0; i < 10 && pose.TrailOpacity > 0; i++)
        {
            float turn = angle - i * .075f;
            var trace = pose.Shoulder + new vec2(MathF.Cos(turn) * radius, MathF.Sin(turn) * radius * .74f);
            var point = Project(Position.X + trace.X, Position.Y + trace.Y);
            float size = MathF.Max(1, scale * .10f * (1 - i / 13f));
            byte opacity = (byte)((126 - 11 * i) * pose.TrailOpacity);
            _canvas.Box(point.X - size / 2, point.Y - size / 2, size, size, new col(241, 219, 159, opacity), .045f);
        }

        var outline = new col(22, 46, 51);
        StrokeAttackPart(pose.Shoulder, pose.Elbow, .20f, outline, scale, .044f);
        StrokeAttackPart(pose.Elbow, pose.Hand, .17f, outline, scale, .044f);
        StrokeAttackPart(pose.Shoulder, pose.Elbow, .13f, new col(75, 145, 143), scale, .043f);
        StrokeAttackPart(pose.Elbow, pose.Hand, .10f, new col(126, 188, 175), scale, .043f);

        vec2 palm = Project(Position.X + pose.Hand.X, Position.Y + pose.Hand.Y);
        float fist = scale * .17f;
        _canvas.Box(palm.X - fist / 2, palm.Y - fist / 2, fist, fist, new col(230, 214, 183), .042f);
        if (!ArmedAttack) return;

        col metal = _attackWeapon == "dawn.copper_blade" ? new(226, 160, 96) : new(176, 195, 195);
        vec2 edge = pose.Hand + blade * .72f;
        StrokeAttackPart(pose.Hand, edge, .15f, outline, scale, .041f);
        StrokeAttackPart(edge, pose.WeaponTip, .09f, outline, scale, .041f);
        StrokeAttackPart(pose.Hand + blade * .10f, edge, .095f, metal, scale, .040f);
        StrokeAttackPart(edge, pose.WeaponTip, .055f, metal, scale, .040f);
    }

    private void StrokeAttackPart(vec2 from, vec2 to, float width, col color, float scale, float depth)
    {
        vec2 start = Project(Position.X + from.X, Position.Y + from.Y);
        vec2 end = Project(Position.X + to.X, Position.Y + to.Y);
        var delta = end - start;
        if (delta.LengthSquared() < .01f) return;
        float pixels = MathF.Max(1, width * scale);
        var normal = new vec2(-delta.Y, delta.X) * (pixels / (2 * delta.Length()));
        _canvas.Stroke(start - normal, end - normal, pixels, color, depth);
    }
}
