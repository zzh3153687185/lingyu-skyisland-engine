using AuraEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
#if DEBUG
    private readonly bool _qaAutoPause=Environment.GetEnvironmentVariable("AURA_QA_AUTOPAUSE")=="1";
#else
    private readonly bool _qaAutoPause=false;
#endif
    private bool _qaPaused;
    private string _qaPauseReason="";
    private readonly record struct QaFrame(bool Moving,string? Gathering,long Remaining,string? Target,double Health,bool Flying,double FlightProgress);
    private QaFrame CaptureQaFrame()
    {
        long remaining=_autoGatherNode is not null&&_save.ResourceNodes.TryGetValue(_autoGatherNode,out var node)?node.Remaining:0;
        return new(HasMouseMove,_autoGatherNode,remaining,_combatTargetId,_save.PlayerHP,_flying,_flightProgress);
    }
    private bool WaitForQaInput()
    {
        if(!_qaAutoPause||!_qaPaused)return false;
        SceneData.World.GlobalData.TimeFlow=false;
        // The same real input resumes and performs its ordinary action. No injected
        // commands, time advances, gifts, fixture state or alternate combat path.
        if(!MouseSystem.IsLeftClick()&&!MouseSystem.IsRightClick()&&Keyboard.GetState().GetPressedKeys().Length==0)return true;
        Console.WriteLine($"dawn.qa.resume gameSeconds={_save.GameSeconds:R} reason={_qaPauseReason}");
        _qaPaused=false;_audio.Resume();return false;
    }
    private void FinishQaFrame(QaFrame before)
    {
        if(!_qaAutoPause||_overlay.Length>0)return;
        string reason="";
        if(_save.PlayerHP<before.Health)reason="QaPauseDamage";
        else if(_flying)
        {
            // Leave time to inspect the real controls before the existing wind band
            // at progress .40. This is an explicit Debug breakpoint, not a flight input.
            if(before.Flying&&before.FlightProgress<.25&&_flightProgress>=.25)reason="QaPauseFlight";
        }
        else if(before.Flying)reason="QaPauseLanding";
        else if(before.Target is not null&&_save.EnemyStates.TryGetValue(before.Target,out var enemy)&&enemy.Defeated)reason="QaPauseTarget";
        else if(before.Gathering is not null&&before.Remaining>0&&_save.ResourceNodes.TryGetValue(before.Gathering,out var node)&&node.Remaining==0)reason="QaPauseGather";
        else if(before.Moving&&!HasMouseMove&&_combatTargetId is null)reason="QaPauseDestination";
        if(reason.Length==0)return;
        _qaPauseReason=reason;_qaPaused=true;SceneData.World.GlobalData.TimeFlow=false;
        Console.WriteLine($"dawn.qa.pause gameSeconds={_save.GameSeconds:R} reason={reason} hp={_save.PlayerHP:R}");
    }
    private void DrawQaPauseBadge()
    {
        if(!_qaAutoPause||_overlay.Length>0)return;
        rect area=_qaPaused?DawnHudLayout.QaPaused:DawnHudLayout.QaActive;
        _canvas.Box(area.X,area.Y,area.Width,area.Height,new col(35,30,18,245),.0005f);
        _canvas.Text(DawnText.Get(_qaPaused?_qaPauseReason:"QaProbeActive"),380,184,1,DawnCanvas.Amber,.0004f);
        if(_qaPaused)_canvas.Text(DawnText.Get("QaPauseContinue"),380,214,1,DawnCanvas.Ink,.0004f);
    }
}
