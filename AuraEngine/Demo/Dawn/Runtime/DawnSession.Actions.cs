using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Development;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private bool _linkingMode;
    private int _deviceSequence;
    private string? NearbyDevice()
        =>FindNearestDevice(_sim.State.Devices.Values,_catalog,Position);

    internal static string? FindNearestDevice(IEnumerable<DawnDeviceState> devices,DawnCatalog catalog,vec2 position)
        =>devices.Select(d=>new{Device=d,Distance=Distance(d.X+catalog.Devices[d.TypeId].Width*.5,d.Y+catalog.Devices[d.TypeId].Height*.5,position)})
            .Where(d=>d.Distance<3).OrderBy(d=>d.Distance).ThenBy(d=>d.Device.Id,StringComparer.Ordinal)
            .Select(d=>d.Device.Id).FirstOrDefault();
    private void Interact()
    {
        if(_flying||_placingType is not null||_linkingMode)return;
        if(!_save.BookAcquired&&Distance(-18,-12,Position)<2)
        {
            var result=_sim.GrantKeyItem("dawn.book");
            if(result.Success){_save.BookAcquired=true;Dialogue(new[]{"DialogueBookTaken","DialogueHome"},Save);}else Result(result);
            return;
        }
        if(_save.Grave is { } grave&&Distance(grave.X,grave.Y,Position)<2)
        {
            DawnGraveRecovery.Recover(_save,_sim.Inventory);
            Toast(DawnText.Get("GraveRecovered"));Save();return;
        }
        var guardian=_save.EnemyStates.Values.FirstOrDefault(e=>e.TypeId=="dawn.enemy.guardian");
        if(guardian is {Defeated:true,DropClaimed:false}&&Distance(guardian.X,guardian.Y,Position)<2)
        {
            var result=_sim.GrantKeyItem("dawn.polyhedron_key");
            if(result.Success){guardian.DropClaimed=true;_save.GuardianKeyClaimed=true;Dialogue(new[]{"DialogueKey"},Save);}else Result(result);
            return;
        }
        if(Distance(-23,-12,Position)<2&&!_save.SealOpen)
        {
            if(_sim.Inventory.Count("dawn.polyhedron_key")==0){Toast(DawnText.Get("DoorNeedsKey"),failure:true);return;}
            if(!_sim.State.UnlockedTech.Contains("dawn.tech.ancient")){Toast(DawnText.Get("NeedAncient"),failure:true);return;}
            _save.SealOpen=true;_sim.RecordGameplayEvent("opened","dawn.cave.seal");Dialogue(new[]{"DialogueSeal"},Save);return;
        }
        if(_save.SealOpen&&!_save.TalismanClaimed&&Distance(-26,-12,Position)<2)
        {
            var result=_sim.GrantKeyItem("dawn.ancient_talisman");
            if(result.Success){_save.TalismanClaimed=true;Dialogue(new[]{"DialogueTalisman"},Save);}else Result(result);return;
        }
        if(Distance(18,-18,Position)<2){SetOverlay("portal");return;}
        if(Distance(27,0,Position)<2||Distance(60,0,Position)<2){_flightPreparation.Open();SetOverlay("flight");return;}
        if(Distance(150,0,Position)<2&&_save.ChapterComplete){Dialogue(new[]{"DialogueArrival"},()=>SetOverlay("ending"));return;}
        string? device=NearbyDevice();
        if(device is not null){_selectedDevice=device;SetOverlay("device");return;}
        if(Distance(-16.5,-12,Position)<2||Distance(-2,0,Position)<2){Dialogue(new[]{NextStoryLine()});return;}
        Toast(DawnText.Get("NothingNearby"),failure:true);
    }
    private string NextStoryLine()
    {
        if(!_save.BookAcquired)return "DialogueBook";
        if(!_sim.State.CompletedQuests.Contains("dawn.quest.first_ingot"))return "DialogueHome";
        if(!_sim.State.CompletedQuests.Contains("dawn.quest.automation"))return "DialoguePower";
        if(!_save.RidgeArrived)return "DialogueFlight";
        if(!_save.GuardianKeyClaimed)return "DialogueGuardian";
        if(!_save.TalismanClaimed)return "DialogueSeal";
        return "DialogueTalisman";
    }
    private void UpdatePlacement()
    {
        if(!MouseSystem.IsLeftClick()||_placingType is null)return;
        var placement=InspectPlacement(SceneData.PlayerController.MouseHandler.WorldPosition);
        if(placement is null)return;
        if(!placement.Check.Success)
        {
            if(IsPlacementGeometryFailure(placement.Check.Code))Toast(PlacementFeedback(placement.Check),failure:true);
            else Result(placement.Check);
            return;
        }
        var result=_sim.TryPlaceDevice(placement.Type.Id,placement.InstanceId,placement.X,placement.Y,placement.Region,placement.Area,placement.OnCopperDeposit);
        Result(result);
        if(result.Success){_deviceSequence=placement.Sequence;_placingType=null;_selectedDevice=placement.InstanceId;SetOverlay("device");Toast(DawnText.Format("ExhibitPlaced",placement.Type.Name),success:true);}
    }
    private void UpdateLinkTarget()=>HandleLinkDrag();
    private bool _linkAwaitingTargetClick;
    private void HandleLinkDrag()
    {
        vec2 mouse=SceneData.PlayerController.MouseHandler.WorldPosition;
        if(_linkSource is null)
        {
            _linkAwaitingTargetClick=false;
            if(!MouseSystem.IsLeftClick())return;
            var source=_sim.State.Devices.Values.FirstOrDefault(d=>Distance(d.X+_catalog.Devices[d.TypeId].Width,d.Y+_catalog.Devices[d.TypeId].Height*.5,mouse)<.65);
            if(source is null||Distance(source.X,source.Y,Position)>5){Toast(DawnText.Get("LinkStartHint"));return;}
            var recipe=source.RecipeId is not null&&_catalog.Recipes.TryGetValue(source.RecipeId,out var r)?r:null;
            string item=source.TypeId=="dawn.device.chest"?source.ChestOutputFilter??"":recipe?.Output??"";
            if(item.Length==0){Toast(DawnText.Get("LinkNeedsRecipe"));return;}
            _linkSource=source.Id;_linkItem=item;
            return;
        }
        if(_linkAwaitingTargetClick)
        {
            if(MouseSystem.IsLeftClick())CompleteLinkGesture(mouse);
            return;
        }
        if(!MouseSystem.IsLeftReleasing())return;
        if(_sim.State.Devices.TryGetValue(_linkSource,out var selected))
        {
            var type=_catalog.Devices[selected.TypeId];
            if(Distance(selected.X+type.Width,selected.Y+type.Height*.5,mouse)<.65)
            {
                _linkAwaitingTargetClick=true;
                Toast(DawnText.Get("LinkClickTargetHint"));
                return;
            }
        }
        CompleteLinkGesture(mouse);
    }
    private void CompleteLinkGesture(vec2 mouse)
    {
        string? sourceId=_linkSource;_linkSource=null;_linkAwaitingTargetClick=false;
        if(sourceId is null)return;
        var target=_sim.State.Devices.Values.FirstOrDefault(d=>d.Id!=sourceId&&Distance(d.X,d.Y+_catalog.Devices[d.TypeId].Height*.5,mouse)<.8);
        if(target is null){Toast(DawnText.Get("LinkSelectionCancelled"));return;}
        if(FindLinkPath(sourceId,target.Id) is null){Toast(DawnText.Get("LinkNoPath"));return;}
        string id="dawn.link."+Guid.NewGuid().ToString("N");
        var result=_sim.TryCreateLink(id,sourceId,target.Id,_linkItem);
        Result(result);
        if(result.Success)Toast(DawnText.Get("LinkCreated"),success:true);
    }
    private int _pathLayoutHash;
    private readonly Dictionary<(string Source,string Target),List<vec2>?> _linkPathCache=new();
    private List<vec2>? FindLinkPath(string sourceId,string targetId)
    {
        var hash=new HashCode();hash.Add(_save.SealOpen);
        foreach(var device in _sim.State.Devices.Values){hash.Add(device.Id);hash.Add(device.X);hash.Add(device.Y);hash.Add(device.TypeId);}
        int signature=hash.ToHashCode();
        if(signature!=_pathLayoutHash){_pathLayoutHash=signature;_linkPathCache.Clear();}
        var key=(sourceId,targetId);
        if(!_linkPathCache.TryGetValue(key,out var path)){path=ComputeLinkPath(sourceId,targetId);_linkPathCache[key]=path;}
        return path;
    }
    private List<vec2>? ComputeLinkPath(string sourceId,string targetId)
    {
        if(!_sim.State.Devices.TryGetValue(sourceId,out var s)||!_sim.State.Devices.TryGetValue(targetId,out var t))return null;
        if(s.AreaId!=t.AreaId)return null;
        var footprints=_sim.State.Devices.Values.Select(d=>
        {
            var type=_catalog.Devices[d.TypeId];return new DawnLinkFootprint(d.Id,d.X,d.Y,type.Width,type.Height);
        }).ToArray();
        return DawnLinkPathfinder.TryFindPath(footprints.First(d=>d.Id==sourceId),footprints.First(d=>d.Id==targetId),footprints,
            p=>DawnMap.Area(p.X)==DawnMap.Area(s.X)&&DawnMap.Walkable(p.X,p.Y,_save.SealOpen),out var path)
            ?path.Select(p=>new vec2((float)p.X,(float)p.Y)).ToList():null;
    }
    private void Eat(string item)
    {
        if(_foodCooldown>0||_save.PlayerHP>=100)return;
        var result=_sim.Inventory.TryExchange(new Dictionary<string,long>{{item,1}},new Dictionary<string,long>());
        if(!result.Success){Result(result);return;}
        _save.PlayerHP=Math.Min(100,_save.PlayerHP+(item=="dawn.berry"?15:40));_foodCooldown=item=="dawn.berry"?2:3;_audio.Play(DawnAudioCue.Interact);Save();
    }
    private void Equip(string instanceId)
    {
        DawnInventorySnapshot inventory=_sim.Inventory.Capture();int index=inventory.Slots.FindIndex(i=>i?.InstanceId==instanceId);
        if(index<0)return;DawnItemStack item=inventory.Slots[index]!;
        if(item.ItemId=="dawn.glider")
        {
            int first=inventory.Slots.FindIndex(i=>i?.ItemId=="dawn.glider");
            (inventory.Slots[first],inventory.Slots[index])=(inventory.Slots[index],inventory.Slots[first]);
        }
        else if(_catalog.Items[item.ItemId].Category is "weapon" or "tool")
        {
            if(index<8)
            {
                SelectHandSlot(index,inventory.Slots);
            }
            else if(inventory.Slots[_handSlot] is not null)
            {
                (inventory.Slots[_handSlot],inventory.Slots[index])=(inventory.Slots[index],inventory.Slots[_handSlot]);
                SelectHandSlot(_handSlot,inventory.Slots);
            }
            else
            {
                DawnInventory.CompactSlots(inventory.Slots);
                int compactedIndex=inventory.Slots.FindIndex(i=>i?.InstanceId==instanceId);
                if(compactedIndex>=8)
                {
                    (inventory.Slots[7],inventory.Slots[compactedIndex])=(inventory.Slots[compactedIndex],inventory.Slots[7]);
                    compactedIndex=7;
                }
                SelectHandSlot(compactedIndex,inventory.Slots);
            }
        }
        DawnInventory.CompactSlots(inventory.Slots);
        _sim.Inventory.Restore(inventory);
        SyncHandSlotWithInventory(inventory.Slots);
        Toast(DawnText.Format("Equipped",_catalog.Items[item.ItemId].Name));Save();
    }
    private void StartFlight()
    {
        if(_flying)return;
        double before=_sim.State.BatteryEnergy;
        bool requireReturnReserve=DawnMap.Area(Position.X)=="dawn.main";
        var result=_sim.TryReserveFlightEnergy(requireReturnReserve);if(!result.Success){Result(result);return;}
        _flightDeparture=Position;_flightReservedEnergy=before-_sim.State.BatteryEnergy;
        _flightOrigin=Position;_flightTarget=Position.X>48?new vec2(27,0):new vec2(60,0);
        _flying=true;_flightReturning=false;_flightProgress=0;_flightLane=0;ResetFlightControls();_flightMouseLaneTarget=_flightPreparation.Consume();SetOverlay("");Save();
        _audio.Play(DawnAudioCue.FlightTakeoff);
    }
    private DawnActionResult CheckFlightReturn()
        =>_sim.CheckFlightAbortReturn(DawnMap.Area(_flightDeparture.X)=="dawn.ridge");
    private void ConfirmFlightReturn()
    {
        if(!_flying||_overlay!="flight_abort")return;
        // Check again at the action boundary, not just while drawing a disabled button.
        // Always use the original land departure, even after repeated return requests.
        var check=CheckFlightReturn();
        if(!check.Success){Result(check);return;}
        _flightTarget=_flightDeparture;_flightOrigin=Position;_flightProgress=0;_flightReturning=true;SetOverlay("");
    }
    private void UpdateFlight(double dt)
    {
        if(_flightControlsReturning!=_flightReturning||_flightControlsOrigin!=_flightOrigin||_flightControlsTarget!=_flightTarget)ResetFlightControls();
        var keys=Microsoft.Xna.Framework.Input.Keyboard.GetState();
        double speed=(_sim.IsGliderFireTuned?1.1:1)*(keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.W)?1.15:keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.S)?.85:_flightMouseSpeed);
        _flightProgress=Math.Min(1,_flightProgress+dt*speed/10);
        bool left=keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.A),right=keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.D);
        if(left||right)
        {
            _flightMouseLaneTarget=null;
            _flightLane=Math.Clamp(_flightLane+(right?1:0)*dt*3-(left?1:0)*dt*3,-3,3);
        }
        else if(_flightMouseLaneTarget is double target)
            _flightLane=Math.Clamp(_flightLane+Math.Clamp(target-_flightLane,-dt*3,dt*3),-3,3);
        vec2 position=vec2.Lerp(_flightOrigin,_flightTarget,(float)_flightProgress)+new vec2(0,(float)(_flightLane*Math.Sin(_flightProgress*Math.PI)));
        SceneData.PlayerController.Entity.Data.Location=position;
        // Fixed wind obstacles are visible in the flight corridor; contact costs health, never more energy.
        if(_flightProgress>.4&&_flightProgress<.55&&Math.Abs(_flightLane)<.7)Damage(10,new vec2(0,-1));
        if(_flightProgress<1)return;
        _flying=false;_flightReservedEnergy=0;ResetFlightControls();SceneData.PlayerController.Entity.Data.Location=_flightTarget;
        _audio.Play(DawnAudioCue.FlightLand);
        if(!_flightReturning&&_flightTarget.X>48)
        {
            bool firstArrival=!_save.RidgeArrived;
            _save.RidgeArrived=true;_sim.RecordGameplayEvent("flight_arrival","dawn.ridge");_sim.RecordDiscovery("dawn.ridge",true);
            if(firstArrival)Dialogue(new[]{"DialogueGuardian"},firstRidgeArrival:true);
        }
        Save();
    }
    private void CrossPortal()
    {
        if(_save.TalismanConsumed||!_save.SealOpen||!_sim.State.UnlockedTech.Contains("dawn.tech.ancient")||Distance(18,-18,Position)>2)
        {Toast(DawnText.Get("PortalUnavailable"));return;}
        var result=_sim.TryConsumeKeyItem("dawn.ancient_talisman");if(!result.Success){Result(result);return;}
        _save.TalismanConsumed=true;_save.ChapterComplete=true;
        SceneData.PlayerController.Entity.Data.Location=new(150,0);_save.RegionId="xuanhuang.arrival";
        _sim.RecordGameplayEvent("arrived","xuanhuang.arrival");_sim.RecordDiscovery("xuanhuang.arrival",true);
        // Commit the actual crossing before any purely visual transition. Closing
        // the window now resumes at the arrival, never consumes a second talisman.
        _save.EndingShown=false;
        Save();BeginPortalPresentation();
    }
}
