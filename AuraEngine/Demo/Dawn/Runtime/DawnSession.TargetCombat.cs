using AuraEngine.Demo.Dawn.Runtime.State;
using System;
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
        CancelTargetCombat();
        CancelMouseMove();
        _autoGatherNode=null;_gatherNode=null;_gatherProgress=0;
        if(Distance(target.X,target.Y,Position)>8)
        {
            Toast(DawnText.Get("TargetCombatTooFar"));
            return true;
        }
        _combatTargetId=target.Id;
        return true;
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

    private void DrawTargetCombat()
    {
        if(_combatTargetId is null||_overlay.Length>0||_flying
            ||!_save.EnemyStates.TryGetValue(_combatTargetId,out var enemy)||enemy.Defeated)return;
        vec2 point=Project(enemy.X,enemy.Y);
        for(int i=0;i<20;i++)
        {
            float angle=i*MathF.Tau/20;
            _canvas.Box(point.X+MathF.Cos(angle)*17-1,point.Y+MathF.Sin(angle)*9-1,3,3,DawnCanvas.Amber,.043f);
        }
        _canvas.Box(368,96,514,74,new col(12,28,32,242),.05f);
        _canvas.HitArea(368,96,514,74,()=>{});
        string name=DawnText.Get(enemy.TypeId=="dawn.enemy.guardian"?"TargetEnemyGuardian":"TargetEnemyMossling");
        _canvas.Text(DawnText.Format("TargetCombatStatus",name,Math.Ceiling(enemy.HP)),382,106,1,DawnCanvas.Amber,.04f);
        _canvas.Text(DawnText.Get("TargetCombatHint"),382,137,1,DawnCanvas.Muted,.04f);
    }
}
