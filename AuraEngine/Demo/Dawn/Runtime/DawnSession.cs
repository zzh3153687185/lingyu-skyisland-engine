using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Development;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>Opt-in WorldScene controller. Simulation and inventory each have one owner.</summary>
public sealed partial class DawnSession : GameEntity<IWorldSceneData>
{
    private DawnCatalog _catalog = null!;
    private DawnPlaythroughState _save = null!;
    private DawnSimulation _sim = null!;
    private DawnSaveStore _store = null!;
    private readonly DawnCanvas _canvas = new();
    private DawnGroundArt _groundArt = null!;
    private DawnWorldArt _worldArt = null!;
    private string _overlay = "";
    private string _overlayBeforePause = "";
    private string _toast = "";
    private bool _toastFailure, _toastSuccess;
    private double _gatherDuration=1;
    private double _toastTime, _attackCooldown, _foodCooldown, _saveClock;
    private string? _selectedDevice, _placingType, _linkSource, _gatherNode;
    private string? _autoGatherNode;
    private string _linkItem = "";
    private double _gatherProgress;
    private vec2 _facing = vec2.UnitY;
    private bool _wasFocused = true, _awaitRelease;
    private string[] _dialogue = Array.Empty<string>();
    private int _dialogueIndex;
    private Action? _dialogueDone;
    private readonly Dictionary<string,EnemyBrain> _brains = new();
    private bool _flying, _flightReturning;
    private double _flightProgress, _flightLane;
    private vec2 _flightOrigin, _flightTarget;
    private vec2 _flightDeparture;
    private double _flightReservedEnergy;
    private float _attackVisual;
    private int _storagePage, _tuningPage, _handSlot;
    private string? _trackedHandItemId, _trackedHandInstanceId;
    private long _limitedCount=1;
    private string? _tuningTarget;
    private bool _captureRequested;
    public bool HasOverlay => _overlay.Length > 0;
    private vec2 Position => SceneData.PlayerController.Entity.Data.Location;
    public override void Initialize(ISceneData data)
    {
        base.Initialize(data);
        InputMethodManager.Instance.CloseInputMethod();
        SceneData.SurfaceManager.WorldUI.RenderOrder=Microsoft.Xna.Framework.Graphics.SpriteSortMode.Deferred;
        _catalog=DawnModule.LoadCatalog();
        _save=DawnModule.Pending ?? throw new InvalidOperationException("Dawn scene has no prepared playthrough state.");
        _sim=new(_catalog,new DawnInventory(_catalog),_save.Simulation);
        SelectHandSlot(_save.SelectedSlot,_sim.Inventory.Capture().Slots);
        InitializeDawnAudio();
        _store=new(DawnModule.SavePath,_catalog);
        SceneData.PlayerController.Entity.Data.Location=new((float)_save.PlayerX,(float)_save.PlayerY);
        SceneData.World.GlobalData.WorldRespawnPoint=new(-18,-12);
        if(_save.GameSeconds==0)SceneData.World.GlobalData.WorldStandardTimeTicks=7000;
        _facing=new((float)_save.FacingX,(float)_save.FacingY);
        AddInstance(_worldArt=new DawnWorldArt(this){Surface=SceneData.SurfaceManager.World});
        AddInstance(_groundArt=new DawnGroundArt(){Surface=SceneData.SurfaceManager.World});
        DawnModule.Current=this;
        Destroy+=(_,_)=>{if(ReferenceEquals(DawnModule.Current,this))DawnModule.Current=null;_audio.Dispose();_canvas.Dispose();_skyCanvas.Dispose();};
        // Time advances only after the pausing introduction is dismissed. Old saves
        // already contain this clock, even if the player walked away without the book.
        if(!_save.BookAcquired && _save.GameSeconds==0) Dialogue(new[]{"DialogueWake","DialogueBook"});
        SyncPlayer(); Save();
    }
    private void SyncPlayer()
    {
        if(SceneData.PlayerController.Entity.Data is InitiativeEntityData entity)
        { entity.BaseMaxHP=100;entity.HP=(long)Math.Ceiling(_save.PlayerHP); }
    }
    public void Save()
    {
        if(_save is null||_sim is null)return;
        // Only a landed flight commits its energy cost. Interrupted saves restore the
        // original land departure and this reservation in a detached snapshot. Abort
        // routes may start in mid-air, so _flightOrigin is not a safe saved position.
        vec2 location=_flying?_flightDeparture:Position;
        _save.PlayerX=location.X;_save.PlayerY=location.Y;
        _save.RegionId=DawnMap.Region(location.X,location.Y);
        _save.FacingX=_facing.X;_save.FacingY=_facing.Y;
        _save.SelectedSlot=_handSlot;
        if(!_flying)_flightReservedEnergy=0; // Landing and death cannot leave a stale refund.
        _save.Simulation=_flying?_sim.CaptureInterruptedFlightState(_flightReservedEnergy):_sim.CaptureState();
        _store.Save(_save);_saveClock=0;
    }
    public object Inspect()
    {
        var inventory=_sim.Inventory.Capture();
        return new
        {
        _save.RunKind,_save.CheckpointId,_save.RegionId,_save.DemoVersion,savePath=DawnModule.SavePath,
        _save.SaveId,_save.IsFixture,buildConfiguration=DawnEquipmentInspection.BuildConfiguration,
        equipment=DawnEquipmentInspection.Project(inventory,_handSlot),
        _save.PlayerHP,position=new{Position.X,Position.Y},inputMode=_flying?"Flight":_overlay.Length>0?_overlay:_placingType is not null?"Placement":_linkingMode?"Linking":"World",
        ui=new
        {
            overlay=_overlay,hasFocus=GameStates.GameOnFocus,worldTimeFlow=SceneData.World.GlobalData.TimeFlow,
            awaitingInputRelease=_awaitRelease,
            qaObservation=new{enabled=_qaAutoPause,paused=_qaPaused,pauseReason=_qaPaused?_qaPauseReason:null}
        },
        _save.GameSeconds,inventory,energy=_sim.State.EnergyPools,batteryEnergy=_sim.State.BatteryEnergy,
        quests=_sim.State.CompletedQuests,technology=_sim.State.UnlockedTech,devices=_sim.State.Devices.Values,
        links=_sim.State.Links.Values,enemies=_save.EnemyStates.Values,grave=_save.Grave,combatTargetId=_combatTargetId,
        flight=new
        {
            flying=_flying,returning=_flightReturning,progress=_flightProgress,lane=_flightLane,
            departure=new{_flightDeparture.X,_flightDeparture.Y},origin=new{_flightOrigin.X,_flightOrigin.Y},target=new{_flightTarget.X,_flightTarget.Y},
            reservedEnergy=_flightReservedEnergy
        },
        audio=new{_audio.IsInitialized,_audio.IsAvailable,_audio.IsPaused,_audio.Muted,_audio.FailureReason}
        };
    }
    private void Toast(string text,bool failure=false,bool success=false){_toast=text;_toastTime=4;_toastFailure=failure;_toastSuccess=success&&!failure;}
    private void Result(DawnActionResult result,DawnAudioCue cue=DawnAudioCue.Interact)
    {
        if(!result.Success)
        {
            string key="Error_"+result.Code;string explanation=DawnText.Get(key);
            if(explanation==key)explanation=DawnText.Get("Error_unknown");
            Toast(DawnText.Format("ActionFailed",explanation),failure:true);_audio.Play(DawnAudioCue.Error);
            DevelopmentRuntime.Log("dawn.action.failed",result.Code+": "+result.Message);
        }
        else {_audio.Play(cue);Save();}
    }
    private void SetOverlay(string value){CancelTargetCombat();CancelMouseMove();_autoGatherNode=null;if(value is not "collector_confirm" and not "pause")_collectorDismantleQuote=null;if(value=="device"&&_overlay!="device"){_devicePage=DevicePage.Overview;_deviceFeedback=null;}if(value!="device"&&_overlay=="device")ResetLocator();_overlay=value;_canvas.ClearInput();_gatherNode=null;_gatherProgress=0;}
    private void PauseSession()
    {
        if(_overlay=="pause")return;
        _overlayBeforePause=_overlay;SetOverlay("pause");_audio.Pause();
    }
    private void ResumeSession()
    {
        string previous=_overlayBeforePause;_overlayBeforePause="";SetOverlay(previous);
    }
    private bool _firstRidgeArrivalPrompt;
    private void Dialogue(string[] keys,Action? done=null,bool firstRidgeArrival=false)
    {_dialogue=keys;_dialogueIndex=0;_dialogueDone=done;_firstRidgeArrivalPrompt=firstRidgeArrival;SetOverlay("dialogue");}
    private void AdvanceDialogue()
    {
        if(++_dialogueIndex<_dialogue.Length)return;
        _firstRidgeArrivalPrompt=false;SetOverlay("");_dialogueDone?.Invoke();_dialogueDone=null;
    }
    public override void Update(IFrameEventArgs args)
    {
        double dt=Math.Clamp(args.TimeElapsed*.016,0,.1);
        UpdateDawnAudio(dt);
        _toastTime=Math.Max(0,_toastTime-dt);_gatherConfirmTime=Math.Max(0,_gatherConfirmTime-dt);_attackVisual=Math.Max(0,_attackVisual-(float)dt);
        if(!GameStates.GameOnFocus)
        {
            SceneData.World.GlobalData.TimeFlow=false;
            if(_wasFocused){_wasFocused=false;_awaitRelease=true;PauseSession();}
            return;
        }
        if(!_wasFocused)InputMethodManager.Instance.CloseInputMethod();
        _wasFocused=true;
        if(GameStates.KeyInput.OnPress(Keys.F12))_captureRequested=true;
        if(_awaitRelease)
        {
            if(Keyboard.GetState().GetPressedKeys().Length==0&&!MouseSystem.IsLeftDown())_awaitRelease=false;
            return;
        }
        if(UpdatePortalPresentation(dt))return;
        if(WaitForQaInput())return;
        QaFrame qaBefore=_qaAutoPause?CaptureQaFrame():default;
        UpdateLocator();
        bool consumed=_canvas.DispatchClick();
        if((_overlay=="inventory"&&GameStates.KeyInput.OnPress(Keys.I))||(_overlay=="craft"&&GameStates.KeyInput.OnPress(Keys.C))||(_overlay=="book"&&GameStates.KeyInput.OnPress(Keys.B))||(_overlay=="map"&&GameStates.KeyInput.OnPress(Keys.M)))
        {SetOverlay("");return;}
        if(GameStates.KeyInput.OnPress(Keys.Escape))
        {
            if(_overlay=="pause")ResumeSession();
            else if(_overlay is "dialogue" or "dead" or "ending")PauseSession();
            else if(_flying)SetOverlay(_overlay=="flight_abort"?"":"flight_abort");
            else if(_placingType is not null||_linkingMode){_placingType=null;_linkSource=null;_linkingMode=false;Toast(DawnText.Get("Cancelled"));}
            else if(_overlay.Length>0)SetOverlay("");
            else PauseSession();
            return;
        }
        if(_overlay=="dialogue"&&(GameStates.KeyInput.OnPress(Keys.E)||GameStates.KeyInput.OnPress(Keys.Space))) {AdvanceDialogue();return;}
        if(_overlay.Length==0&&!_flying)
        {
            if(GameStates.KeyInput.OnPress(Keys.I))SetOverlay("inventory");
            else if(GameStates.KeyInput.OnPress(Keys.C))SetOverlay("craft");
            else if(GameStates.KeyInput.OnPress(Keys.B))SetOverlay(_save.BookAcquired?"book":"controls");
            else if(GameStates.KeyInput.OnPress(Keys.M))SetOverlay("map");
            else if(GameStates.KeyInput.OnPress(Keys.L)){_linkSource=null;SetOverlay("links");}
            else if(GameStates.KeyInput.OnPress(Keys.F1))SetOverlay("controls");
        }
        // Device windows are deliberately realtime; all other overlays pause the simulation.
        bool paused=_overlay.Length>0&&_overlay is not "device" and not "storage" and not "production";
        SceneData.World.GlobalData.TimeFlow=!paused;
        if(paused){SyncPlayer();return;}
        _save.GameSeconds+=dt;_saveClock+=dt;
        _save.InvulnerabilitySeconds=Math.Max(0,_save.InvulnerabilitySeconds-dt);
        _attackCooldown=Math.Max(0,_attackCooldown-dt);_foodCooldown=Math.Max(0,_foodCooldown-dt);
        if(_flying)
        {
            UpdateFlight(dt);
            // First ridge arrival opens a pausing dialogue during UpdateFlight.
            // Do not advance enemies or production after that overlay appears.
            // A lethal flight hit must still reach the existing death handling below.
            if(_overlay=="dialogue"&&_save.PlayerHP>0)
            {SceneData.World.GlobalData.TimeFlow=false;SyncPlayer();return;}
        }
        else if(_overlay.Length==0)
        {
            for(int slot=0;slot<8;slot++)if(GameStates.KeyInput.OnPress((Keys)((int)Keys.D1+slot)))SelectHandSlot(slot);
            if(MouseSystem.IsRightClick()&&!_canvas.IsPointerOverControl())
            {
                CancelTargetCombat();
                _autoGatherNode=null;
                if(_placingType is not null||_linkingMode){_placingType=null;_linkSource=null;_linkingMode=false;Toast(DawnText.Get("Cancelled"));}
                else if(!RequestMouseMove(SceneData.PlayerController.MouseHandler.WorldPosition))Toast(DawnText.Get("NavigationBlocked"));
            }
            bool moved=Move(dt);
            if(_combatTargetId is null)moved=MoveMouse(dt)||moved;
            if(!consumed)
            {
                if(_placingType is not null)UpdatePlacement();
                else if(_linkingMode)HandleLinkDrag();
                else
                {
                    if(GameStates.KeyInput.OnPress(Keys.E))
                    {
                        Interact();
                        // Dialogue and travel prompts pause immediately; equipment
                        // windows remain realtime as in the existing overlay policy.
                        if(_save.PlayerHP>0&&_overlay.Length>0&&_overlay is not "device" and not "storage" and not "production")
                        {SceneData.World.GlobalData.TimeFlow=false;SyncPlayer();return;}
                    }
                    if(GameStates.KeyInput.OnPress(Keys.Q))Eat("dawn.berry");
                    if(GameStates.KeyInput.OnPress(Keys.R))Eat("dawn.healing_paste");
                    if(MouseSystem.IsLeftClick())
                    {
                        vec2 mouse=SceneData.PlayerController.MouseHandler.WorldPosition;
                        if(!TrySelectCombatTarget(mouse))
                        {
                            CancelTargetCombat();
                            var resource=_save.ResourceNodes.Values.Where(n=>n.Remaining>0&&Distance(n.X,n.Y,mouse)<1&&Distance(n.X,n.Y,Position)<=2).OrderBy(n=>Distance(n.X,n.Y,mouse)).FirstOrDefault();
                            _autoGatherNode=resource?.Id;
                            if(resource is null)Attack();else CancelMouseMove();
                        }
                    }
                    bool targeted=_combatTargetId is not null;
                    if(targeted)moved=UpdateTargetCombat(dt,!moved)||moved;
                    if(!targeted)Gather(dt,moved);
                }
            }
        }
        foreach(var node in _save.ResourceNodes.Values)
            if(node.Remaining==0&&node.RespawnDelaySeconds>0)
            {node.RespawnSeconds+=dt;if(node.RespawnSeconds>=node.RespawnDelaySeconds){node.Remaining=node.MaxAmount;node.RespawnSeconds=0;}}
        UpdateEnemies(dt);
        _sim.SetBatteryCharging(!_flying,DawnMap.Area(Position.X),Position.X,Position.Y);
        _sim.Advance(dt);
        UpdateProductionAudio();
        string region=DawnMap.Region(Position.X,Position.Y);
        _save.RegionId=region;
        if(_sim.EventCount("discovered",region)==0)_sim.RecordDiscovery(region,region is "dawn.ridge" or "xuanhuang.arrival");
        if(_save.PlayerHP<=0)Die();
        SyncHandSlotWithInventory(_sim.Inventory.Capture().Slots);
        SyncPlayer();
        if(_saveClock>=15)Save();
        if(_save.ChapterComplete&&!_save.EndingShown&&_overlay.Length==0){_save.EndingShown=true;SetOverlay("ending");Save();}
        FinishQaFrame(qaBefore);
    }
    private bool CanStand(vec2 p)
    {
        if(!DawnMap.Walkable(p.X,p.Y,_save.SealOpen))return false;
        foreach(var d in _sim.State.Devices.Values)
        {
            var type=_catalog.Devices[d.TypeId];
            if(p.X>d.X-.15&&p.X<d.X+type.Width+.15&&p.Y>d.Y-.15&&p.Y<d.Y+type.Height+.15)return false;
        }
        return true;
    }
    private bool Move(double seconds)
    {
        var keys=Keyboard.GetState();
        vec2 delta=new((keys.IsKeyDown(Keys.D)||keys.IsKeyDown(Keys.Right)?1:0)-(keys.IsKeyDown(Keys.A)||keys.IsKeyDown(Keys.Left)?1:0),
            (keys.IsKeyDown(Keys.S)||keys.IsKeyDown(Keys.Down)?1:0)-(keys.IsKeyDown(Keys.W)||keys.IsKeyDown(Keys.Up)?1:0));
        if(delta==vec2.Zero)return false;
        CancelTargetCombat();
        CancelMouseMove();
        delta/=delta.Length();_facing=delta;delta*=3.5f*(float)seconds;
        vec2 p=Position;
        if(CanStand(p+new vec2(delta.X,0)))p+=new vec2(delta.X,0);
        if(CanStand(p+new vec2(0,delta.Y)))p+=new vec2(0,delta.Y);
        SceneData.PlayerController.Entity.Data.Location=p;
        return true;
    }
    private void Gather(double dt,bool moved)
    {
        if(moved){_autoGatherNode=null;_gatherNode=null;_gatherProgress=0;return;}
        if(_autoGatherNode is null&&!MouseSystem.IsLeftDown()){_gatherNode=null;_gatherProgress=0;return;}
        vec2 mouse=SceneData.PlayerController.MouseHandler.WorldPosition;
        var node=_autoGatherNode is not null?_save.ResourceNodes.GetValueOrDefault(_autoGatherNode):_save.ResourceNodes.Values.Where(n=>n.Remaining>0&&Distance(n.X,n.Y,mouse)<1.0&&Distance(n.X,n.Y,Position)<=2).OrderBy(n=>Distance(n.X,n.Y,mouse)).FirstOrDefault();
        if(node is null||node.Remaining<=0||Distance(node.X,node.Y,Position)>2){_autoGatherNode=null;_gatherNode=null;_gatherProgress=0;return;}
        bool tool=_sim.Inventory.Count("dawn.crude_tool")>0;
        if(DawnGatherAction.MissingTool(node,tool,ref _autoGatherNode)){Toast(DawnText.Get("NeedTool"),failure:true);return;}
        if(_gatherNode!=node.Id){_gatherNode=node.Id;_gatherProgress=0;}
        _gatherProgress+=dt;
        _gatherDuration=tool&&node.ItemId is "dawn.wood" or "dawn.stone"?.65:1;
        if(_gatherProgress<_gatherDuration)return;
        var (result,amount)=DawnGatherAction.Attempt(_sim,node,ref _autoGatherNode);
        if(!result.Success){Result(result);_gatherProgress=0;return;}
        _gatherProgress=0;
        _gatherConfirmPoint=new vec2((float)node.X,(float)node.Y);_gatherConfirmTime=.48;
        _audio.Play(DawnAudioCue.Harvest);Toast(DawnText.Format("Gathered",_catalog.Items[node.ItemId].Name,amount),success:true);
    }
    private void SelectHandSlot(int slotIndex, IReadOnlyList<DawnItemStack?>? slots = null)
    {
        _handSlot = Math.Clamp(slotIndex, 0, 7);
        IReadOnlyList<DawnItemStack?> currentSlots = slots ?? _sim.Inventory.Capture().Slots;
        DawnItemStack? stack = _handSlot < currentSlots.Count ? currentSlots[_handSlot] : null;
        _trackedHandItemId = stack?.ItemId;
        _trackedHandInstanceId = stack?.InstanceId;
    }

    private void SyncHandSlotWithInventory(IReadOnlyList<DawnItemStack?> slots)
    {
        _handSlot = Math.Clamp(_handSlot, 0, 7);
        DawnItemStack? current = _handSlot < slots.Count ? slots[_handSlot] : null;
        if (_trackedHandItemId is null)
        {
            _trackedHandItemId = current?.ItemId;
            _trackedHandInstanceId = current?.InstanceId;
            return;
        }
        if (current is not null && current.ItemId == _trackedHandItemId && current.InstanceId == _trackedHandInstanceId)
        {
            return;
        }
        int matchedIndex = -1;
        if (_trackedHandInstanceId is not null)
        {
            for (int i = 0; i < slots.Count && i < 8; i++)
            {
                if (slots[i]?.InstanceId == _trackedHandInstanceId)
                {
                    matchedIndex = i;
                    break;
                }
            }
        }
        else
        {
            for (int i = 0; i < slots.Count && i < 8; i++)
            {
                if (slots[i]?.ItemId == _trackedHandItemId)
                {
                    matchedIndex = i;
                    break;
                }
            }
        }
        if (matchedIndex >= 0)
        {
            _handSlot = matchedIndex;
            current = slots[_handSlot];
        }
        _trackedHandItemId = current?.ItemId;
        _trackedHandInstanceId = current?.InstanceId;
    }

    internal string? EquippedToolOrWeaponId()
    {
        DawnInventorySnapshot inventory = _sim.Inventory.Capture();
        if (_handSlot < 0 || _handSlot >= inventory.Slots.Count || _handSlot >= 8)
        {
            return null;
        }
        DawnItemStack? held = inventory.Slots[_handSlot];
        if (held is null || !_catalog.Items.TryGetValue(held.ItemId, out DawnItemDefinition? definition))
        {
            return null;
        }
        return definition.Category is "tool" or "weapon" ? held.ItemId : null;
    }

    internal bool IsUsingHeldToolOrWeapon => _attackVisual > 0f || _gatherNode is not null;
    internal float AttackVisualRemaining => _attackVisual;
    internal double GatherProgress => _gatherProgress;
    internal vec2 FacingDirection => _facing;

    private static double Distance(double x,double y,vec2 point)=>Math.Sqrt((point.X-x)*(point.X-x)+(point.Y-y)*(point.Y-y));
}
