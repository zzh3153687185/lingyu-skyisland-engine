using AuraEngine.Demo.Dawn.Simulation;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private void DrawObjectiveCard(DawnQuestDefinition? quest, rect area)
    {
        bool canOpenGuide = quest is not null && _overlay.Length == 0 && !_flying;
        if (_overlay.Length == 0) _canvas.HitArea(area.X, area.Y, area.Width, area.Height, () => { });
        _canvas.Skin("panel", area.X, area.Y, area.Width, area.Height, .10f);
        _canvas.Picture("Demo/Dawn/Art/UI/icon_quest.png", area.X + 13, area.Y + 7, 22, 22, depth: .05f);
        int completed = _sim.State.CompletedQuests.Count;
        int total = _catalog.Quests.Count;
        _canvas.Text(DawnText.Format("ExhibitObjectiveProgress", completed, total), area.X + 40, area.Y + 10, 1, DawnCanvas.Muted);
        float left = area.X + 17, width = area.Width - 34;
        _canvas.Text(FitUiText(quest?.Name ?? DawnText.Get("ChapterComplete"), width, 1.25f),
            left, area.Y + 34, 1.25f, DawnCanvas.Amber);
        _canvas.Box(left, area.Y + 58, width, 3, new col(44, 68, 65), .065f);
        if (total > 0 && completed > 0)
            _canvas.Box(left, area.Y + 58, width * Math.Clamp((float)completed / total, 0, 1), 3, DawnCanvas.Amber, .06f);
        if (quest is null) return;

        var step = DawnObjectiveHints.Next(quest.Id, _save, _sim, _catalog);
        _canvas.Text(DawnText.Get("ObjectiveNext"), left, area.Y + 71, 1, DawnCanvas.Jade);
        float actionLeft = left;
        if (step.Shortcut is string shortcut)
        {
            _canvas.Skin("panel_soft", left, area.Y + 93, 24, 24, .08f);
            _canvas.Text(shortcut, left + 8, area.Y + 97, 1, DawnCanvas.Amber);
            actionLeft += 31;
        }
        _canvas.Text(FitUiText(step.Text, width - (actionLeft - left), 1.12f), actionLeft, area.Y + 96, 1.12f);

        const int guideWidth = 76;
        if (step.Detail is string detail)
            _canvas.Text(FitUiText(detail, width - (canOpenGuide ? guideWidth + 6 : 0)),
                left, area.Y + 121, 1, DawnCanvas.Muted);
        if (canOpenGuide)
        {
            float guideX = area.Right - guideWidth - 15;
            _canvas.Skin("btn_normal", guideX, area.Y + 117, guideWidth, 23, .08f);
            _canvas.Text(DawnText.Get("ObjectiveGuide"), guideX + 6, area.Y + 120, 1, DawnCanvas.Jade);
            _canvas.HitArea(guideX, area.Y + 117, guideWidth, 23, () => SetOverlay("objective_guide"));
        }
    }

    private void DrawObjectiveGuide(DawnQuestDefinition? quest)
    {
        if (quest is null) return;
        _canvas.Text(quest.Name, 220, 161, 1.45f, DawnCanvas.Amber, .012f);
        var hint = DawnText.Get("Hint_" + quest.Id[(quest.Id.LastIndexOf('.') + 1)..]);
        string[] lines = hint.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            float y = 213 + 86 * i;
            _canvas.Skin("panel_soft", 220, y, 835, 71, .018f);
            _canvas.Text((i + 1).ToString(), 239, y + 18, 1.15f, DawnCanvas.Jade, .012f);
            UiTextBlock(lines[i], 274, y + 17, 757, 1.1f, maxLines: 2, depth: .012f);
        }
    }
}
