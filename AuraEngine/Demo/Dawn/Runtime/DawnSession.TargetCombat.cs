using AuraEngine.Demo.Dawn.Runtime.State;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    // Input intent belongs to this live session, never the persistent playthrough.
    private string? _combatTargetId;
    private double _combatRepathSeconds;
    private vec2 _combatPathGoal;

    private void CancelTargetCombat()
    {
        if(_combatTargetId is not null)CancelMouseMove();
        _combatTargetId=null;
        _combatRepathSeconds=0;
    }

    private bool TrySelectCombatTarget(vec2 mouse)
    {
        // Props are bottom-centre anchored. Match their visible body, rather than
        // requiring an invisible click on the feet of the taller guardian.
        var target=_save.EnemyStates.Values
            .Where(enemy=>!enemy.Defeated&&DawnMap.Area(enemy.X)==DawnMap.Area(Position.X)&&HitsEnemyBody(enemy,mouse))
            .OrderBy(enemy=>Distance(enemy.X,enemy.Y-(enemy.TypeId=="dawn.enemy.guardian"?1.35:.425),mouse))
            .FirstOrDefault();
        if(target is null)return false;
        return BeginTargetCombat(target);
    }

    private bool BeginTargetCombat(DawnEnemyState target)
    {
        // Capture the existing intentions before the unchanged cancellation path.
        string tooFarHint=TargetTooFarFeedbackKey(_combatTargetId is not null,HasMouseMove,_autoGatherNode is not null);
        CancelTargetCombat();
        CancelMouseMove();
        _autoGatherNode=null;_gatherNode=null;_gatherProgress=0;
        if(Distance(target.X,target.Y,Position)>8)
        {
            Toast(DawnText.Get(tooFarHint));
            return true;
        }
        _combatTargetId=target.Id;
        return true;
    }

    internal static string TargetTooFarFeedbackKey(bool hadCombatTarget,bool hadMouseMove,bool hadAutoGather)
        =>hadCombatTarget||hadMouseMove||hadAutoGather?"TargetCombatTooFarInterrupted":"TargetCombatTooFar";

    // Existing friend test assembly can exercise this query without a session, GL or public API.
    internal static DawnEnemyState? FindNearestCombatTarget(IEnumerable<DawnEnemyState> enemies,vec2 position,Func<DawnEnemyState,bool> canTarget)
        =>enemies.Where(enemy=>!enemy.Defeated&&enemy.HP>0&&DawnMap.Area(enemy.X)==DawnMap.Area(position.X)
                &&Distance(enemy.X,enemy.Y,position)<=8&&canTarget(enemy))
            .OrderBy(enemy=>Distance(enemy.X,enemy.Y,position)).ThenBy(enemy=>enemy.Id,StringComparer.Ordinal).FirstOrDefault();

    private DawnEnemyState? NearestCombatTarget()
    {
        vec2 position=Position;
        return FindNearestCombatTarget(_save.EnemyStates.Values,position,
            enemy=>ClearLine(position,new vec2((float)enemy.X,(float)enemy.Y)));
    }

    internal static DawnEnemyState? FindRidgeArrivalGuardian(IEnumerable<DawnEnemyState> enemies,vec2 position,Func<DawnEnemyState,bool> canTarget)
        =>DawnMap.Area(position.X)=="dawn.ridge"
            ?FindNearestCombatTarget(enemies.Where(e=>e.TypeId=="dawn.enemy.guardian"),position,canTarget):null;

    private bool IsFirstRidgeArrivalPrompt()=>_overlay=="dialogue"&&_firstRidgeArrivalPrompt&&
        _dialogueIndex==_dialogue.Length-1&&_save.RidgeArrived&&!_flying&&
        _save.PlayerHP>0&&DawnMap.Area(Position.X)=="dawn.ridge";

    private DawnEnemyState? RidgeArrivalGuardian()
    {
        vec2 position=Position;
        return FindRidgeArrivalGuardian(_save.EnemyStates.Values,position,
            enemy=>ClearLine(position,new vec2((float)enemy.X,(float)enemy.Y)));
    }

    private void EngageRidgeArrivalGuardian()
    {
        if(!IsFirstRidgeArrivalPrompt())return;
        AdvanceDialogue();
        if(!CanUseMouseNavigation())return;
        // Closing the dialogue clears old intents; query the actual living guardian again.
        var target=RidgeArrivalGuardian();
        if(target is null){Toast(DawnText.Get("TargetCombatNoNearby"));return;}
        BeginTargetCombat(target);
    }

    private void SelectNearestCombatTarget()
    {
        if(!CanUseMouseNavigation())return;
        // Re-query on the input frame: the draw-time candidate may have moved or died.
        var target=NearestCombatTarget();
        if(target is null){Toast(DawnText.Get("TargetCombatNoNearby"));return;}
        BeginTargetCombat(target);
    }

    private static bool HitsEnemyBody(DawnEnemyState enemy,vec2 mouse)
    {
        bool guardian=enemy.TypeId=="dawn.enemy.guardian";
        double halfWidth=guardian?1:.55,height=guardian?2.7:.85;
        // A small visual margin covers the existing bounce/squash animation.
        return mouse.X>=enemy.X-halfWidth-.12&&mouse.X<=enemy.X+halfWidth+.12
            &&mouse.Y>=enemy.Y-height-.12&&mouse.Y<=enemy.Y+.12;
    }

    private bool UpdateTargetCombat(double seconds,bool allowMovement)
    {
        if(_combatTargetId is null)return false;
        if(!CanUseMouseNavigation()
            ||!_save.EnemyStates.TryGetValue(_combatTargetId,out var enemy)||enemy.Defeated)
        {
            CancelTargetCombat();
            return false;
        }
        if(DawnMap.Area(enemy.X)!=DawnMap.Area(Position.X)||Distance(enemy.X,enemy.Y,Position)>8)
        {
            CancelTargetCombat();
            Toast(DawnText.Get("TargetCombatLost"));
            return false;
        }
        vec2 target=new((float)enemy.X,(float)enemy.Y);
        if(InAttackRange(target))
        {
            CancelMouseMove();
            AttackAt(target,enemy.Id);
            if(enemy.Defeated)CancelTargetCombat();
            return false;
        }
        _combatRepathSeconds=Math.Max(0,_combatRepathSeconds-seconds);
        // Reuse the ordinary bounded A* and its per-edge collision checks. A
        // moving enemy does not grant a direct, obstacle-ignoring chase vector.
        if(!HasMouseMove||(_combatRepathSeconds<=0&&(target-_combatPathGoal).Length()>.35f))
        {
            if(!RequestMouseMove(target))
            {
                CancelTargetCombat();
                Toast(DawnText.Get("TargetCombatBlocked"));
                return false;
            }
            _combatPathGoal=target;
            _combatRepathSeconds=.25;
        }
        bool moved=allowMovement&&MoveMouse(seconds);
        if(InAttackRange(target))
        {
            CancelMouseMove();
            AttackAt(target,enemy.Id);
            if(enemy.Defeated)CancelTargetCombat();
        }
        return moved;
    }

    private (DawnEnemyState? Enemy,DawnEnemyState? Candidate) ResolveTargetCombat()
    {
        if(!CanUseMouseNavigation())return (null,null);
        var enemy=_combatTargetId is not null&&_save.EnemyStates.TryGetValue(_combatTargetId,out var current)&&!current.Defeated?current:null;
        var candidate=enemy is null?NearestCombatTarget():null;
        return (enemy,candidate);
    }

    private void DrawTargetCombat(DawnEnemyState? enemy,DawnEnemyState? candidate)
    {
        if(enemy is null&&candidate is null)return;
        if(enemy is not null)
        {
            vec2 point=Project(enemy.X,enemy.Y);
            for(int i=0;i<20;i++)
            {
                float angle=i*MathF.Tau/20;
                _canvas.Box(point.X+MathF.Cos(angle)*17-1,point.Y+MathF.Sin(angle)*9-1,3,3,DawnCanvas.Amber,.043f);
            }
        }
        rect area=DawnHudLayout.CombatCard;
        _canvas.Box(area.X,area.Y,area.Width,area.Height,new col(12,28,32,242),.09f);
        _canvas.HitArea(area.X,area.Y,area.Width,area.Height,()=>{});
        if(enemy is not null)
        {
            string name=DawnText.Get(enemy.TypeId=="dawn.enemy.guardian"?"TargetEnemyGuardian":"TargetEnemyMossling");
            _canvas.Text(FitUiText(DawnText.Format("TargetCombatStatus",name,Math.Ceiling(enemy.HP)),318),382,106,1,DawnCanvas.Amber,.04f);
            UiButton(DawnText.Get("TargetCombatCancel"),718,101,150,CancelTargetCombat);
            _canvas.Text(DawnText.Get("TargetCombatHint"),382,145,1,DawnCanvas.Muted,.04f);
        }
        else
        {
            UiButton(DawnText.Get("TargetCombatNearby"),382,101,240,SelectNearestCombatTarget);
            string name=DawnText.Get(candidate!.TypeId=="dawn.enemy.guardian"?"TargetEnemyGuardian":"TargetEnemyMossling");
            _canvas.Text(FitUiText(name,230),638,113,1,DawnCanvas.Amber,.04f);
            _canvas.Text(DawnText.Get("TargetCombatNearbyHint"),382,145,1,DawnCanvas.Muted,.04f);
        }
    }
}
