using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Framework;
using AuraEngine.Sandbox.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private vec2 _attackDirection = vec2.UnitY;
    private DawnAttackStyle _attackStyle;

    private sealed class EnemyBrain
    {
        public string Phase="idle";
        public double Timer;
        public vec2 Direction;
        public int ExtraCharges;
        public double HitSeconds;
    }
    private bool ClearLine(vec2 a,vec2 b)
    {
        int steps=Math.Max(1,(int)Math.Ceiling((b-a).Length()*5));
        for(int i=1;i<steps;i++)if(!DawnMap.Walkable(a.X+(b.X-a.X)*i/steps,a.Y+(b.Y-a.Y)*i/steps,_save.SealOpen))return false;
        return true;
    }
    private void Attack()=>AttackAt(SceneData.PlayerController.MouseHandler.WorldPosition);
    private bool InAttackRange(vec2 target)=>(target-Position).Length()<=1.3&&ClearLine(Position,target);
    private void AttackAt(vec2 target,string? onlyTargetId=null)
    {
        if(_attackCooldown>0)return;
        vec2 direction=target-Position;
        if(direction.LengthSquared()>.01)_facing=direction/direction.Length();
        _attackDirection = _facing;
        _attackStyle = _sim.Inventory.Capture().Slots[_handSlot]?.ItemId switch
        {
            "dawn.copper_blade" => DawnAttackStyle.CopperBlade,
            "dawn.stone_blade" => DawnAttackStyle.StoneBlade,
            _ => DawnAttackStyle.Unarmed
        };
        _attackCooldown=.45;
        _attackVisual=DawnAttackMotion.Duration;
        UpdatePlayerAttackSprite();
        _audio.Play(DawnAudioCue.Attack);
        int damage = _attackStyle switch { DawnAttackStyle.CopperBlade => 20, DawnAttackStyle.StoneBlade => 12, _ => 5 };
        foreach(var enemy in _save.EnemyStates.Values.Where(e=>!e.Defeated&&(onlyTargetId is null||e.Id==onlyTargetId)))
        {
            vec2 ep=new((float)enemy.X,(float)enemy.Y),delta=ep-Position;
            if(!InAttackRange(ep)||delta.X*_facing.X+delta.Y*_facing.Y<-.1)continue;
            enemy.HP=Math.Max(0,enemy.HP-damage);
            if(_brains.TryGetValue(enemy.Id,out var hitBrain))hitBrain.HitSeconds=.16;
            if(enemy.HP>0)continue;
            enemy.Defeated=true;enemy.RespawnSeconds=0;_sim.RecordGameplayEvent("killed",enemy.TypeId);
            _audio.Play(DawnAudioCue.EnemyDefeated);
            if(enemy.TypeId!="dawn.enemy.guardian")
            {
                var drop=_sim.Inventory.TryExchange(new Dictionary<string,long>(),new Dictionary<string,long>{{"dawn.berry",1}});
                if(!drop.Success)
                {
                    if(drop.Code=="inventory_full"){Toast(DawnText.Get("EnemyDropInventoryFull"));_audio.Play(DawnAudioCue.Error);}
                    else Result(drop);
                }
            }
            Save();
        }
    }

    private void UpdatePlayerAttackSprite()
    {
        int sprite = DawnAttackMotion.SpriteIndex(_attackDirection, _attackVisual, _attackStyle);
        PlayerEntityTemplate.SetAttackSprite(SceneData.PlayerController.Entity.Data, sprite);
    }
    private void UpdateEnemies(double dt)
    {
        foreach(var enemy in _save.EnemyStates.Values)
        {
            bool guardian=enemy.TypeId=="dawn.enemy.guardian";
            if(enemy.Defeated)
            {
                if(!guardian&&(enemy.RespawnSeconds+=dt)>=90)
                {enemy.Defeated=false;enemy.HP=30;enemy.X=enemy.SpawnX;enemy.Y=enemy.SpawnY;_brains.Remove(enemy.Id);}
                continue;
            }
            if(!_brains.TryGetValue(enemy.Id,out var brain))_brains.Add(enemy.Id,brain=new());
            brain.HitSeconds=Math.Max(0,brain.HitSeconds-dt);
            vec2 ep=new((float)enemy.X,(float)enemy.Y);
            double distance=Distance(enemy.X,enemy.Y,Position);
            bool active=!_flying&&DawnMap.Area(enemy.X)==DawnMap.Area(Position.X)&&distance<(guardian?11:6)&&Distance(-18,-12,Position)>6&&Distance(0,0,Position)>6;
            brain.Timer=Math.Max(0,brain.Timer-dt);
            if(!active)
            {
                brain.Phase="idle";vec2 home=new((float)enemy.SpawnX,(float)enemy.SpawnY);
                if((home-ep).Length()>.1)ep=StepEnemy(ep,home-ep,1.5*dt);
            }
            else if(brain.Phase=="windup")
            {
                if(brain.Timer<=0)
                {
                    if(guardian){brain.Phase="charge";brain.Timer=.6;}
                    else {if(distance<1.5&&ClearLine(ep,Position))Damage(10,Position-ep);brain.Phase="recover";brain.Timer=1.5;}
                }
            }
            else if(brain.Phase=="charge")
            {
                ep=StepEnemy(ep,brain.Direction,8*dt);
                if((ep-Position).Length()<1.05)Damage(22,brain.Direction);
                if(brain.Timer<=0)
                {
                    if(brain.ExtraCharges>0){brain.ExtraCharges--;brain.Phase="windup";brain.Timer=.6;brain.Direction=Position-ep;if(brain.Direction.Length()>.01)brain.Direction/=brain.Direction.Length();}
                    else {brain.Phase="recover";brain.Timer=1.2;}
                }
            }
            else if(brain.Phase=="recover")
            {if(brain.Timer<=0)brain.Phase="idle";}
            else if(distance<(guardian?3:1.2)&&ClearLine(ep,Position))
            {
                brain.Phase="windup";brain.Timer=guardian?.8:.4;brain.Direction=Position-ep;
                if(brain.Direction.Length()>.01)brain.Direction/=brain.Direction.Length();
                brain.ExtraCharges=guardian&&enemy.HP<90?1:0;
            }
            else ep=StepEnemy(ep,Position-ep,(guardian?2.4:2.2)*dt);
            enemy.X=ep.X;enemy.Y=ep.Y;
        }
    }
    private vec2 StepEnemy(vec2 from,vec2 direction,double length)
    {
        float distance=direction.Length();if(distance<.001)return from;
        vec2 next=from+direction/distance*(float)Math.Min(length,distance);
        return CanStand(next)?next:from;
    }
    private void Damage(double amount,vec2 direction)
    {
        if(_save.InvulnerabilitySeconds>0||_save.PlayerHP<=0)return;
        _save.PlayerHP=Math.Max(0,_save.PlayerHP-amount);_save.InvulnerabilitySeconds=.6;
        _autoGatherNode=null;_gatherNode=null;_gatherProgress=0;CancelMouseMove();
        if(direction.Length()>.01&&!_flying)
        {vec2 next=Position+direction/direction.Length()*.4f;if(CanStand(next))SceneData.PlayerController.Entity.Data.Location=next;}
        _audio.Play(DawnAudioCue.Hit);
    }
    private void Die()
    {
        if(_overlay=="dead")return;
        _audio.Play(DawnAudioCue.Death);
        CancelTargetCombat();
        vec2 gravePoint=_flying?_flightDeparture:Position;
        var drops=new Dictionary<string,long>();var snapshot=_sim.Inventory.Capture();
        foreach(var group in snapshot.Slots.Where(s=>s is not null&&_catalog.Items[s.ItemId].Category=="material").GroupBy(s=>s!.ItemId))
        {long count=group.Sum(s=>s!.Amount)/4;if(count>0)drops[group.Key]=count;}
        var result=_sim.Inventory.TryExchange(drops,new Dictionary<string,long>());
        if(!result.Success)throw new InvalidOperationException("Death inventory transaction rejected: "+result.Code);
        if(_save.Grave is { } old)foreach(var item in old.Items)drops[item.Key]=drops.GetValueOrDefault(item.Key)+item.Value;
        _save.Grave=drops.Count==0?null:new DawnGraveState{X=gravePoint.X,Y=gravePoint.Y,RegionId=DawnMap.Region(gravePoint.X,gravePoint.Y),Items=drops};
        _flying=false;_placingType=null;_linkSource=null;_linkingMode=false;
        _save.PlayerHP=100;_save.InvulnerabilitySeconds=3;
        SceneData.PlayerController.Entity.Data.Location=new(-18,-12);_save.RegionId="dawn.cave";
        Save();SetOverlay("dead");
    }
}
