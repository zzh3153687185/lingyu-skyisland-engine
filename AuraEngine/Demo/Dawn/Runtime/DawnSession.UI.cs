using AuraEngine.Demo.Dawn.Simulation;
using AuraEngine.Framework;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private int _productionPage, _linksPage, _craftingPage, _inventoryPage, _bookPage, _deviceRecipePage, _deviceInputPage;
    private long _storageTransfer = 1;
    private string? _deviceUiId;

    private static float UiTextWidth(string text,float size=1)
    {
        if(text.Any(c=>c>='\u2E80'))size=MathF.Max(1,size);
        return Fonts.Unifont.MeasureString(text).X*size*16f/Fonts.Unifont.Font.LineSpacing;
    }
    private static string FitUiText(string text,float width,float size=1)
    {
        if(UiTextWidth(text,size)<=width)return text;
        string ellipsis=DawnText.Get("UiEllipsis");
        int length=text.Length;
        while(length>0&&UiTextWidth(text[..length]+ellipsis,size)>width)length--;
        return text[..length]+ellipsis;
    }
    private void UiButton(string text,float x,float y,float width,Action action,bool enabled=true)
    {
        // Disabled controls still own their rectangle; clicks must not reach the world.
        _canvas.HitArea(x,y,width,38,()=>{});
        _canvas.Button(FitUiText(text,width-24),x,y,width,action,enabled);
    }
    private void UiItemButton(string itemId,string text,float x,float y,float width,Action action,bool enabled=true)
    {
        bool icon=_canvas.HasItemIcon(itemId);
        _canvas.HitArea(x,y,width,38,()=>{});
        _canvas.Button(FitUiText(text,width-(icon?60:24)),x,y,width,action,enabled,icon?itemId:null);
    }
    private void UiTextBlock(string text,float x,float y,float width,float size=1,col? color=null,int maxLines=3,float depth=.01f)
    {
        float lineHeight=MathF.Max(1,size)*16+4;
        var line=new StringBuilder();int row=0;
        foreach(char character in text.Replace("\r", ""))
        {
            if(character=='\n'||UiTextWidth(line.ToString()+character,size)>width)
            {
                _canvas.Text(row==maxLines-1?FitUiText(line.ToString()+DawnText.Get("UiEllipsis"),width,size):line.ToString(),x,y+row*lineHeight,size,color,depth);
                if(++row>=maxLines)return;
                line.Clear();if(character=='\n')continue;
            }
            line.Append(character);
        }
        if(line.Length>0&&row<maxLines)_canvas.Text(line.ToString(),x,y+row*lineHeight,size,color,depth);
    }
    private void ReportUiAction(DawnActionResult result, string? success = null,DawnAudioCue cue=DawnAudioCue.Interact)
    {
        Result(result,cue);
        if(result.Success)Toast(success??DawnText.Get("ActionCompleted"));
    }
    private void DrawActionFeedback()
    {
        DrawQaPauseBadge();
        if(_toastTime<=0||_overlay is not ("portal_transition" or "ending"))return;
        _canvas.Box(195,647,890,40,new col(15,29,33,248),.002f);
        _canvas.Text(_toast,210,659,.9f,DawnCanvas.Amber,.001f);
    }
    private vec2 Project(double x,double y)
    {
        vec2 screen=new vec2((float)x,(float)y)*SceneData.Camera.ViewTransform+GameStates.Global.Window.Size*.5f;
        return(screen-_canvas.Offset)/_canvas.Scale;
    }
    public override void Draw(IFrameEventArgs args)
    {
        _canvas.Begin();
        if(_overlay=="portal_transition"){DrawPortalPresentation();DrawActionFeedback();return;}
        if(_overlay=="ending"){DrawChapterEnding();DrawActionFeedback();return;}
        var combat=ResolveTargetCombat();
        var placement=ResolvePlacementPreview();
        var hud=new DawnHudVisibility(_overlay.Length==0,_save.RunKind=="developer",
            combat.Enemy is not null||combat.Candidate is not null,
            _overlay.Length==0&&(_placingType is not null||_linkingMode),
            placement is not null,
            _flying,_flying&&_overlay.Length==0,_qaAutoPause&&_overlay.Length==0,_qaPaused);
        DrawWorldMarkers(hud);
        DrawPlacementPreview(placement);
        DrawCombatAndTravel();
        DrawTargetCombat(combat.Enemy,combat.Candidate);
        DrawPlayHud();
        if(_overlay.Length==0&&(_placingType is not null||_linkingMode))
        {
            string hint=DawnText.Get(_placingType is not null?"PlacementHint":"LinkDragHint");
            int separator=hint.IndexOf('：');
            if(separator>=0)hint=hint[..(separator+1)]+"\n"+hint[(separator+1)..];
            rect hintArea=DawnHudLayout.PlacementHint;
            _canvas.Box(hintArea.X,hintArea.Y,hintArea.Width,hintArea.Height,new col(12,28,32,245),.035f);
            _canvas.HitArea(hintArea.X,hintArea.Y,hintArea.Width,hintArea.Height,()=>{});
            UiTextBlock(hint,210,519,860,1,DawnCanvas.Amber,2);
        }
        if(_flying)
        {
            rect progressArea=DawnHudLayout.FlightProgress;
            _canvas.Box(progressArea.X,progressArea.Y,progressArea.Width,progressArea.Height,new col(12,28,32,235),.05f);
            _canvas.Text(DawnText.Format("FlightProgress",Math.Round(_flightProgress*100)),465,120,1.2f,DawnCanvas.Jade,.04f);
            DrawFlightControls();
        }
        if(_overlay.Length==0){DrawActionFeedback();return;}
        _canvas.HitArea(0,0,1280,720,()=>{});
        _canvas.Box(0,0,1280,720,new col(4,13,18,185),.025f);
        _canvas.Box(190,76,900,565,new col(17,34,39,250),.022f);
        _canvas.Box(190,76,900,3,DawnCanvas.Jade,.020f);
        _canvas.Text(DawnText.Get("Panel_"+_overlay),216,98,1.5f,DawnCanvas.Jade,.015f);
        if(_overlay is not "dialogue" and not "dead")UiButton(DawnText.Get("Close"),940,94,120,()=>{if(_overlay=="pause")ResumeSession();else SetOverlay("");});
        switch(_overlay)
        {
            case "inventory":DrawInventory();break;
            case "craft":DrawCrafting();break;
            case "book":DrawBook();break;
            case "device":DrawDevice();break;
            case "storage":DrawStorage();break;
            case "tuning":DrawTuning();break;
            case "production":DrawProduction();break;
            case "links":DrawLinks();break;
            case "dialogue":
                _canvas.Text(DawnText.Get(_dialogue[_dialogueIndex]),225,200,1.2f);
                UiButton(DawnText.Get("NextDialogue"),710,540,320,AdvanceDialogue);break;
            case "pause":
                _canvas.Text(DawnText.Get("PauseDescription"),220,180,1.1f);
                UiButton(DawnText.Get("Resume"),220,300,340,ResumeSession);
                UiButton(DawnText.Get("Save"),220,355,340,()=>{Save();Toast(DawnText.Get("Saved"));});
                UiButton(DawnText.Get("CaptureScreen"),620,355,340,()=>{ResumeSession();_captureRequested=true;});
                DrawWindowSizeControls();
                UiButton(DawnText.Get(_audio.Muted?"AudioUnmute":"AudioMute"),620,518,340,()=>_audio.Muted=!_audio.Muted);
                UiButton(DawnText.Get("BackToTitle"),220,410,340,()=>{Save();SceneData.World.Dispose();DawnModule.Current=null;GameStates.ChangeScene(new DawnTitleScene());});break;
            case "flight":
            {
                bool requireReturnReserve=DawnMap.Area(Position.X)=="dawn.main";
                var check=_sim.CheckFlightEnergy(requireReturnReserve);
                double required=_sim.FlightEnergyCost*(requireReturnReserve?2:1);
                UiTextBlock(DawnText.Format("FlightHelp",_sim.State.BatteryEnergy,_sim.FlightEnergyCost,required),220,180,820,1.1f,maxLines:7);
                UiTextBlock(DawnText.Get(requireReturnReserve?"FlightOutboundReserve":"FlightInboundReserve"),220,350,820,1,DawnCanvas.Jade,2);
                if(!check.Success)UiTextBlock(DawnText.Get("Error_"+check.Code),220,405,820,1,DawnCanvas.Amber,2);
                UiButton(DawnText.Get("Takeoff"),220,490,340,StartFlight,check.Success);break;
            }
            case "flight_abort":
            {
                var returnCheck=CheckFlightReturn();
                UiTextBlock(DawnText.Get("FlightAbortHelp"),220,180,820,1.1f,maxLines:6);
                if(!returnCheck.Success)UiTextBlock(DawnText.Format("FlightAbortReturnBlocked",_sim.State.BatteryEnergy,_sim.FlightEnergyCost),220,300,820,1,DawnCanvas.Amber,3);
                UiButton(DawnText.Get("ReturnFlight"),220,390,340,ConfirmFlightReturn,returnCheck.Success);break;
            }
            case "portal":
                DrawPortalConfirmation();break;
            case "dead":
                _canvas.Text(DawnText.Get("DeathHelp"),220,180,1.1f);
                UiButton(DawnText.Get("Awaken"),220,440,340,()=>SetOverlay(""));break;
            case "ending":
                DrawChapterEnding();break;
            case "map":DrawMap();break;
            default:
                _canvas.Text(DawnText.Get("AllControls"),220,170,1.1f);
                if(_overlay=="controls")_canvas.Text(DawnText.Get("ControlsFooter"),220,470,1,DawnCanvas.Muted);
                break;
        }
        DrawActionFeedback();
    }
    private void DrawInventory()
    {
        var inventory=_sim.Inventory.Capture();
        int pages=Math.Max(1,(inventory.Slots.Count+11)/12);_inventoryPage=Math.Clamp(_inventoryPage,0,pages-1);
        for(int i=0;i<12&&_inventoryPage*12+i<inventory.Slots.Count;i++)
        {
            int row=i/4,column=i%4;float x=220+column*210,y=154+row*122;
            var stack=inventory.Slots[_inventoryPage*12+i];_canvas.Box(x,y,200,112,new Color(29,51,52),.018f);
            if(stack is null)continue;
            bool icon=_canvas.ItemIcon(stack.ItemId,x+8,y+8,40,40);
            UiTextBlock(_catalog.Items[stack.ItemId].Name,x+(icon?56:8),y+7,icon?136:184,1,maxLines:2,depth:.012f);
            _canvas.Text(stack.Amount.ToString(),x+8,y+50,1,DawnCanvas.Amber,.012f);
            var device=_catalog.Devices.Values.FirstOrDefault(d=>d.ItemId==stack.ItemId);
            if(device is not null)UiButton(DawnText.Get("Place"),x+6,y+70,188,()=>{_placingType=device.Id;SetOverlay("");});
            else if(_catalog.Items[stack.ItemId].Category=="weapon"||stack.ItemId=="dawn.glider")
            {string instance=stack.InstanceId!;UiButton(DawnText.Get("Equip"),x+6,y+70,188,()=>Equip(instance));}
        }
        DrawPages(_inventoryPage,pages,530,p=>_inventoryPage=p);
        float keyTextX=220;
        foreach(string key in inventory.KeyItems.Keys)
            if(_canvas.ItemIcon(key,keyTextX,569,28,28))keyTextX+=34;
        if(keyTextX>220)keyTextX+=4;
        _canvas.Text(FitUiText(DawnText.Get("Keys")+string.Join(" / ",inventory.KeyItems.Keys.Select(k=>_catalog.Items[k].Name)),1060-keyTextX),keyTextX,574,1,DawnCanvas.Jade,.01f);
        UiButton(DawnText.Get("EatBerry"),220,598,280,()=>Eat("dawn.berry"));
        UiButton(DawnText.Get("ProductionOverview"),550,598,340,()=>SetOverlay("production"));
    }
    private void DrawCrafting()
    {
        var recipes=_catalog.Recipes.Values.Where(r=>r.Station=="hand").ToList();
        int pages=Math.Max(1,(recipes.Count+5)/6);_craftingPage=Math.Clamp(_craftingPage,0,pages-1);
        UiTextBlock(DawnText.Get("CraftingHelp"),220,150,840,1,DawnCanvas.Muted,1);
        int i=0;foreach(var recipe in recipes.Skip(_craftingPage*6).Take(6))
        {
            float x=220+(i%2)*420,y=185+(i/2)*122;i++;
            var r=recipe;bool unlocked=r.RequiredTechnology is null||_sim.State.UnlockedTech.Contains(r.RequiredTechnology);
            string output=_catalog.Items[r.Output].Name;
            UiItemButton(r.Output,DawnText.Format("CraftOutputLabel",output,r.OutputAmount),x,y,390,
                ()=>ReportUiAction(_sim.TryCraftHand(r.Id),DawnText.Format("CraftCompleted",output,r.OutputAmount),DawnAudioCue.Craft),unlocked);
            bool enough=r.Inputs.All(p=>_sim.Inventory.Count(p.Key)>=p.Value);
            UiTextBlock(string.Join(DawnText.Get("MaterialSeparator"),r.Inputs.Select(p=>DawnText.Format("MaterialStock",_catalog.Items[p.Key].Name,_sim.Inventory.Count(p.Key),p.Value))),x,y+43,390,1,enough?DawnCanvas.Muted:DawnCanvas.Amber,2);
            _canvas.Text(FitUiText(unlocked?DawnText.Get(enough?"CraftReady":"CraftMissing"):DawnText.Format("RequiresTechnology",_catalog.Technologies[r.RequiredTechnology!].Name),390),x,y+85,1,unlocked?DawnCanvas.Muted:DawnCanvas.Amber,.012f);
        }
        DrawPages(_craftingPage,pages,570,p=>_craftingPage=p);
    }
    private void DrawBook()
    {
        _canvas.Text(DawnText.Format("ResearchPoints",_sim.State.TechPoints,_sim.State.XP),220,150,1.1f,DawnCanvas.Amber,.01f);
        var technologies=_catalog.Technologies.Values.ToList();int pages=Math.Max(1,(technologies.Count+5)/6);_bookPage=Math.Clamp(_bookPage,0,pages-1);
        int i=0;foreach(var technology in technologies.Skip(_bookPage*6).Take(6))
        {
            var t=technology;float x=220+(i%2)*420,y=190+(i/2)*118;i++;
            bool learned=_sim.State.UnlockedTech.Contains(t.Id);
            UiButton(DawnText.Format(learned?"LearnedTech":"LearnTech",t.Name,t.Cost),x,y,390,()=>ReportUiAction(_sim.TryResearch(t.Id),cue:DawnAudioCue.Research),!learned);
            UiTextBlock(DawnText.Get("Tech_"+t.Id.Split('.').Last()),x,y+44,390,1,DawnCanvas.Muted,3);
        }
        DrawPages(_bookPage,pages,570,p=>_bookPage=p);
    }
    private void DrawDevice()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var device)){SetOverlay("");return;}
        string id=device.Id;var type=_catalog.Devices[device.TypeId];
        if(_deviceUiId!=id){_deviceUiId=id;_deviceRecipePage=0;_deviceInputPage=0;}
        _canvas.Text(FitUiText(DawnText.Format("DeviceStatus",type.Name,DawnText.Get("Status_"+device.Status),device.Durability,device.MaxDurability),840),220,151,1,DawnCanvas.Amber,.01f);
        UiTextBlock(DevicePowerSummary(device),220,177,840,1,DawnCanvas.Muted,2);
        var recipes=_catalog.Recipes.Values.Where(r=>r.Station==device.TypeId).ToList();
        int recipePages=Math.Max(1,(recipes.Count+1)/2);_deviceRecipePage=Math.Clamp(_deviceRecipePage,0,recipePages-1);
        int row=0;foreach(var recipe in recipes.Skip(_deviceRecipePage*2).Take(2))
        {
            string rid=recipe.Id;float y=224+row++*86;
            bool unlocked=recipe.RequiredTechnology is null||_sim.State.UnlockedTech.Contains(recipe.RequiredTechnology);
            UiItemButton(recipe.Output,DawnText.Format(device.RecipeId==rid?"SelectedRecipeLabel":"SelectRecipeLabel",recipe.Name),220,y,390,
                ()=>{var result=_sim.TrySetRecipe(id,rid);ReportUiAction(result,DawnText.Format("RecipeSelected",recipe.Name));if(result.Success)_deviceInputPage=0;},unlocked);
            UiTextBlock(unlocked?DawnText.Format("RecipeOutputSummary",_catalog.Items[recipe.Output].Name,recipe.OutputAmount,recipe.BaseSeconds,recipe.EnergyPerSecond)
                :DawnText.Format("RequiresTechnology",_catalog.Technologies[recipe.RequiredTechnology!].Name),220,y+42,390,1,unlocked?DawnCanvas.Muted:DawnCanvas.Amber,2);
        }
        var selected=device.RecipeId is null?null:_catalog.Recipes[device.RecipeId];
        var inputs=selected?.Inputs.ToList()??new List<KeyValuePair<string,long>>();
        int inputPages=Math.Max(1,(inputs.Count+1)/2);_deviceInputPage=Math.Clamp(_deviceInputPage,0,inputPages-1);
        row=0;foreach(var input in inputs.Skip(_deviceInputPage*2).Take(2))
        {
            string item=input.Key;long stored=device.Inputs.GetValueOrDefault(item)?.Amount??0,missing=Math.Max(0,input.Value-stored);
            float y=224+row++*86;
            UiTextBlock(DawnText.Format("DeviceInputStock",_catalog.Items[item].Name,stored,input.Value,_sim.Inventory.Count(item)),640,y,405,1,missing>_sim.Inventory.Count(item)?DawnCanvas.Amber:DawnCanvas.Muted,2);
            UiButton(DawnText.Format("FeedMissing",missing),640,y+42,405,()=>ReportUiAction(_sim.TryFeedDevice(id,item,missing)),missing>0);
        }
        if(recipePages>1)DrawCompactPages(_deviceRecipePage,recipePages,220,400,390,p=>_deviceRecipePage=p);
        if(inputPages>1)DrawCompactPages(_deviceInputPage,inputPages,640,400,405,p=>_deviceInputPage=p);
        if(device.TypeId=="dawn.device.chest")UiButton(DawnText.Get("OpenStorage"),640,238,405,()=>{_storagePage=0;SetOverlay("storage");});
        if(device.TypeId=="dawn.device.spirit_collector")UiTextBlock(DawnText.Get("CollectorOperationHelp"),220,230,820,1,DawnCanvas.Muted,4);
        if(recipes.Count>0&&selected is null)UiTextBlock(DawnText.Get("SelectRecipeFirst"),640,230,405,1,DawnCanvas.Amber,2);
        else if(recipes.Count>0&&inputs.Count==0)UiTextBlock(DawnText.Get("NoManualInput"),640,230,405,1,DawnCanvas.Muted,2);
        _canvas.Text(FitUiText(selected is null?DawnText.Get("NoProductionRecipe"):DawnText.Format("CurrentProduction",device.ProgressSeconds,selected.BaseSeconds,_catalog.Items[selected.Output].Name,device.Output.Amount,device.Continuous?DawnText.Get("Continuous"):DawnText.Format("RemainingBatches",device.RemainingBatches)),840),220,448,1,DawnCanvas.Ink,.01f);
        _canvas.Text(DawnText.Format("DeviceActual",device.Last60SecondsOutput,device.Last60SecondsEnergy),220,473,1,DawnCanvas.Muted,.01f);
        bool production=recipes.Count>0;
        bool hasOutput=device.TypeId=="dawn.device.chest"
            ?device.ChestOutputFilter is string filter&&(device.ChestStock.GetValueOrDefault(filter)?.Amount??0)>0
            :device.Output.Amount>0;
        UiButton(DawnText.Get("TakeOutput"),220,498,240,()=>ReportUiAction(_sim.TryTakeOutput(id)),hasOutput);
        UiButton(DawnText.Format("SetLimitedCount",_limitedCount),490,498,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,false,_limitedCount)),production);
        UiButton(DawnText.Get("SetContinuous"),760,498,240,()=>ReportUiAction(_sim.TrySetProductionMode(id,true)),production);
        UiButton(DawnText.Get("Repair"),220,544,195,()=>ReportUiAction(_sim.TryRepairDevice(id)));
        UiButton(DawnText.Get("Dismantle"),425,544,195,()=>{var result=_sim.TryDismantleDevice(id);ReportUiAction(result);if(result.Success)SetOverlay("");});
        UiButton(DawnText.Get("BeginLinking"),630,544,195,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
        UiButton(DawnText.Get("OpenTuning"),835,544,210,()=>{_tuningPage=0;_tuningTarget=null;SetOverlay("tuning");},device.TypeId=="dawn.device.assembler");
        UiButton(DawnText.Get("Minus"),220,590,54,()=>_limitedCount=Math.Max(0,_limitedCount-1),production);
        _canvas.Text(DawnText.Format("BatchSelection",_limitedCount),286,602,1,DawnCanvas.Muted,.01f);
        UiButton(DawnText.Get("Plus"),440,590,54,()=>_limitedCount=Math.Min(999,_limitedCount+1),production);
        UiTextBlock(DawnText.Get("RepairCostHint"),520,592,525,1,DawnCanvas.Muted,2);
    }
    private void DrawCompactPages(int page,int pages,float x,float y,float width,Action<int> change)
    {
        UiButton(DawnText.Get("PreviousPage"),x,y,112,()=>change(page-1),page>0);
        _canvas.Text(DawnText.Format("Page",page+1,pages),x+130,y+11,1,DawnCanvas.Muted,.01f);
        UiButton(DawnText.Get("NextPage"),x+width-112,y,112,()=>change(page+1),page<pages-1);
    }
    private void DrawPlayHud()
    {
        rect dock=DawnHudLayout.PlayDock;
        bool pointers=DawnHudLayout.PlayHudTakesPointer(_overlay);
        _canvas.Box(dock.X,dock.Y,dock.Width,dock.Height,new col(8,22,26,236),.12f);
        _canvas.Box(dock.X,dock.Y,dock.Width,2,DawnCanvas.Jade,.11f);
        if(pointers)_canvas.HitArea(dock.X,dock.Y,dock.Width,dock.Height,()=>{});
        _canvas.Text(DawnText.Get("Title"),DawnHudLayout.PlayTitle.X,DawnHudLayout.PlayTitle.Y,1.4f,DawnCanvas.Jade);
        if(_save.RunKind=="developer")
            _canvas.Text(FitUiText(DawnText.Format("DeveloperBadge",_save.CheckpointId),DawnHudLayout.PlayDeveloperBadge.Width),DawnHudLayout.PlayDeveloperBadge.X,DawnHudLayout.PlayDeveloperBadge.Y,1,DawnCanvas.Amber);
        DrawVitals();
        DrawQuickSlots(pointers);
        DrawHeldAction(DawnHudLayout.PlayBerry,"dawn.berry",DawnText.Get("ToolbarBerry"),()=>Eat("dawn.berry"),pointers);
        DrawHeldAction(DawnHudLayout.PlayMedicine,"dawn.healing_paste",DawnText.Get("ToolbarMedicine"),()=>Eat("dawn.healing_paste"),pointers);
        DrawQuestPrompt();
        if(pointers)DrawShelf();
    }
    private static col HealthColor(DawnHealthTone tone) => tone switch
    {
        DawnHealthTone.Critical=>new col(214,78,66),
        DawnHealthTone.Caution=>DawnCanvas.Amber,
        _=>DawnCanvas.Jade
    };
    private void DrawVitals()
    {
        rect vitals=DawnHudLayout.PlayVitals;
        double hp=_save.PlayerHP;
        DawnHealthTone tone=DawnHudLayout.HealthTone(hp);
        col color=HealthColor(tone);
        string label=DawnText.Format("Health",Math.Ceiling(hp));
        if(tone==DawnHealthTone.Critical)label+="  "+DawnText.Get("HudCritical");
        _canvas.Text(FitUiText(label,vitals.Width),vitals.X,vitals.Y,1,tone==DawnHealthTone.Steady?DawnCanvas.Ink:color,.04f);
        rect track=DawnHudLayout.HealthTrack;
        _canvas.Box(track.X,track.Y,track.Width,track.Height,new col(32,24,22),.08f);
        float fill=DawnHudLayout.HealthFillWidth(hp);
        if(fill>0)_canvas.Box(track.X,track.Y,fill,track.Height,color,.07f);
        if(tone==DawnHealthTone.Critical)
        {
            float pulse=.55f+.45f*MathF.Abs(MathF.Sin((float)_save.GameSeconds*5f));
            HudFrame(new rect(track.X-2,track.Y-2,track.Width+4,track.Height+4),color*pulse);
        }
        var pool=_sim.State.EnergyPools.GetValueOrDefault(DawnMap.Area(Position.X));
        col battery=DawnHudLayout.ResourcePresent(_sim.State.BatteryEnergy)?DawnCanvas.Muted:DawnCanvas.Amber;
        _canvas.Text(FitUiText(DawnText.Format("Battery",_sim.State.BatteryEnergy),vitals.Width),vitals.X,vitals.Y+30,1,battery,.04f);
        _canvas.Text(FitUiText(DawnText.Format("Energy",pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0),vitals.Width),vitals.X,vitals.Y+46,1,DawnCanvas.Muted,.04f);
    }
    private void DrawQuickSlots(bool pointers)
    {
        var slots=_sim.Inventory.Capture().Slots;
        for(int i=0;i<DawnHudLayout.QuickSlotCount;i++)
        {
            int index=i;
            rect area=DawnHudLayout.QuickSlot(index);
            var item=slots[i];
            bool selected=index==_handSlot,empty=item is null;
            _canvas.Box(area.X,area.Y,area.Width,area.Height,selected?new col(36,78,72,245):empty?new col(10,22,26,160):new col(16,36,40,235),.09f);
            if(item is not null)
            {
                _canvas.ItemIcon(item.ItemId,area.X+16,area.Y+6,28,26,null,.05f);
                _canvas.Text(FitUiText(_catalog.Items[item.ItemId].Name,area.Width-6),area.X+3,area.Y+40,1,DawnCanvas.Ink,.03f);
                _canvas.Text(item.Amount.ToString(),area.X+area.Width-22,area.Y+3,.75f,selected?DawnCanvas.Amber:DawnCanvas.Ink,.02f);
            }
            else HudCorners(area,DawnCanvas.Muted);
            if(selected)HudFrame(area,DawnCanvas.Jade);
            _canvas.Text((i+1).ToString(),area.X+4,area.Y+3,.75f,DawnCanvas.Amber,.02f);
            if(pointers)_canvas.HitArea(area.X,area.Y,area.Width,area.Height,()=>{_handSlot=index;Save();});
        }
    }
    private void DrawHeldAction(rect area,string itemId,string label,Action action,bool pointers)
    {
        long count=_sim.Inventory.Count(itemId);
        bool enabled=DawnHudLayout.ConsumableAvailable(_flying,count);
        _canvas.Box(area.X,area.Y,area.Width,area.Height,enabled?new col(18,40,44,240):new col(12,22,26,180),.09f);
        _canvas.ItemIcon(itemId,area.X+8,area.Y+4,26,24,enabled?col.White:col.White*.45f,.05f);
        _canvas.Text(count.ToString(),area.X+area.Width-20,area.Y+3,.75f,enabled?DawnCanvas.Amber:DawnCanvas.Muted,.02f);
        _canvas.Text(FitUiText(label,area.Width-6),area.X+3,area.Y+38,1,enabled?DawnCanvas.Ink:DawnCanvas.Muted,.03f);
        if(!enabled)HudCorners(area,DawnCanvas.Muted);
        if(pointers)_canvas.HitArea(area.X,area.Y,area.Width,area.Height,enabled?action:()=>{});
    }
    private void DrawQuestPrompt()
    {
        rect area=DawnHudLayout.PlayQuest;
        _canvas.Box(area.X,area.Y,area.Width,area.Height,new col(12,30,34,210),.1f);
        if(DawnHudLayout.PlayHudTakesPointer(_overlay))_canvas.HitArea(area.X,area.Y,area.Width,area.Height,()=>{});
        if(_toastTime>0)
        {
            UiTextBlock(_toast,area.X+8,area.Y+6,area.Width-16,1,DawnCanvas.Amber,2,.04f);
            return;
        }
        var quest=_catalog.Quests.Values.FirstOrDefault(q=>!_sim.State.CompletedQuests.Contains(q.Id));
        _canvas.Text(FitUiText(quest?.Name??DawnText.Get("ChapterComplete"),area.Width-16),area.X+8,area.Y+4,1,DawnCanvas.Amber,.04f);
        if(quest is not null)UiTextBlock(DawnText.Get("Hint_"+quest.Id.Split('.').Last()),area.X+8,area.Y+24,area.Width-16,1,DawnCanvas.Muted,2,.04f);
    }
    private void DrawShelf()
    {
        rect interact=DawnHudLayout.ShelfButton(0);
        UiButton(DawnText.Get("HudInteract"),interact.X,interact.Y,interact.Width,Interact,!_flying&&_placingType is null&&!_linkingMode);
        rect inventory=DawnHudLayout.ShelfButton(1);
        UiButton(DawnText.Get("ToolbarInventory"),inventory.X,inventory.Y,inventory.Width,()=>SetOverlay("inventory"),!_flying);
        rect craft=DawnHudLayout.ShelfButton(2);
        UiButton(DawnText.Get("ToolbarCraft"),craft.X,craft.Y,craft.Width,()=>SetOverlay("craft"),!_flying);
        rect pause=DawnHudLayout.ShelfButton(3);
        UiButton(DawnText.Get("ToolbarPause"),pause.X,pause.Y,pause.Width,PauseSession);
        rect book=DawnHudLayout.ShelfButton(4);
        UiButton(DawnText.Get("ToolbarBookShort"),book.X,book.Y,book.Width,()=>SetOverlay(_save.BookAcquired?"book":"controls"),!_flying);
        rect map=DawnHudLayout.ShelfButton(5);
        UiButton(DawnText.Get("ToolbarMap"),map.X,map.Y,map.Width,()=>SetOverlay("map"),!_flying);
        rect links=DawnHudLayout.ShelfButton(6);
        UiButton(DawnText.Get("ToolbarLinks"),links.X,links.Y,links.Width,()=>SetOverlay("links"),!_flying);
        rect controls=DawnHudLayout.ShelfButton(7);
        UiButton(DawnText.Get("HudControls"),controls.X,controls.Y,controls.Width,()=>SetOverlay("controls"),!_flying);
    }
    private void HudFrame(rect area,col color,float depth=.03f)
    {
        _canvas.Box(area.X,area.Y,area.Width,2,color,depth);
        _canvas.Box(area.X,area.Bottom-2,area.Width,2,color,depth);
        _canvas.Box(area.X,area.Y,2,area.Height,color,depth);
        _canvas.Box(area.Right-2,area.Y,2,area.Height,color,depth);
    }
    private void HudCorners(rect area,col color)
    {
        const float t=10,w=2;
        _canvas.Box(area.X,area.Y,t,w,color,.03f);
        _canvas.Box(area.X,area.Y,w,t,color,.03f);
        _canvas.Box(area.Right-t,area.Y,t,w,color,.03f);
        _canvas.Box(area.Right-w,area.Y,w,t,color,.03f);
        _canvas.Box(area.X,area.Bottom-w,t,w,color,.03f);
        _canvas.Box(area.X,area.Bottom-t,w,t,color,.03f);
        _canvas.Box(area.Right-t,area.Bottom-w,t,w,color,.03f);
        _canvas.Box(area.Right-w,area.Bottom-t,w,t,color,.03f);
    }
    private void DrawStorage()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var chest)||chest.TypeId!="dawn.device.chest")return;
        string id=chest.Id;var items=_catalog.Items.Values.Where(i=>!i.Critical).ToList();
        int pages=Math.Max(1,(items.Count+4)/5);_storagePage=Math.Clamp(_storagePage,0,pages-1);
        UiTextBlock(DawnText.Get("StorageDescription"),220,150,840,1,DawnCanvas.Muted,2);
        _canvas.Text(DawnText.Get("TransferQuantity"),220,194,.9f,DawnCanvas.Muted);
        foreach(var choice in new[]{1L,10L,long.MaxValue})
        {
            long quantity=choice;float x=choice==1?550:choice==10?690:830;
            string label=QuantityLabel(choice);
            UiButton(_storageTransfer==choice?DawnText.Format("SelectedQuantity",label):label,x,185,125,()=>_storageTransfer=quantity);
        }
        long used=ChestUsedSlots(chest);int inventoryUsed=_sim.Inventory.Capture().Slots.Count(s=>s is not null);
        _canvas.Text(FitUiText(DawnText.Format("StorageCapacity",used,inventoryUsed,chest.ChestOutputFilter is { } filter?_catalog.Items[filter].Name:DawnText.Get("NoFilter")),840),220,238,1,DawnCanvas.Jade);
        int row=0;foreach(var item in items.Skip(_storagePage*5).Take(5))
        {
            string iid=item.Id;long stock=chest.ChestStock.GetValueOrDefault(iid)?.Amount??0;
            float y=270+row++*52;
            UiTextBlock(DawnText.Format("StockCount",item.Name,stock,_sim.Inventory.Count(iid)),220,y+5,315,1,maxLines:2);
            UiButton(DawnText.Format("DepositQuantity",QuantityLabel(_storageTransfer)),550,y,125,()=>DepositChest(chest,iid),_sim.Inventory.Count(iid)>0);
            UiButton(DawnText.Format("WithdrawQuantity",QuantityLabel(_storageTransfer)),690,y,125,()=>
            {
                var result=_sim.TryTakeChestItem(id,iid,_storageTransfer);
                ReportUiAction(result,DawnText.Format("StorageWithdrawn",_catalog.Items[iid].Name,result.Amount));
            },stock>0);
            UiButton(DawnText.Get(chest.ChestOutputFilter==iid?"FilterSelected":"Filter"),830,y,215,()=>ReportUiAction(_sim.TrySetChestFilter(id,iid)),true);
        }
        UiButton(DawnText.Get("PreviousPage"),220,552,180,()=>_storagePage--,_storagePage>0);
        _canvas.Text(DawnText.Format("Page",_storagePage+1,pages),430,564,.9f);
        UiButton(DawnText.Get("NextPage"),600,552,180,()=>_storagePage++,_storagePage<pages-1);
        UiButton(DawnText.Get("BackToDevice"),810,552,230,()=>SetOverlay("device"));
    }
    private void DrawTuning()
    {
        if(_selectedDevice is null||!_sim.State.Devices.TryGetValue(_selectedDevice,out var assembler)||assembler.TypeId!="dawn.device.assembler"||Distance(assembler.X+1,assembler.Y+1,Position)>3)
        {_canvas.Text(DawnText.Get("NeedAssembler"),220,170);return;}
        var candidates=_sim.Inventory.Capture().Slots.Where(s=>s is not null&&(s.ItemId=="dawn.glider"||_catalog.Devices.Values.Any(d=>d.ItemId==s.ItemId&&d.Id is not "dawn.device.spirit_collector" and not "dawn.device.chest"))).Select(s=>s!).ToList();
        UiTextBlock(DawnText.Get("TuningDescription"),220,150,840,1,DawnCanvas.Muted,3);
        int pages=Math.Max(1,(candidates.Count+5)/6);_tuningPage=Math.Clamp(_tuningPage,0,pages-1);
        int row=0;foreach(var item in candidates.Skip(_tuningPage*6).Take(6))
        {
            string instance=item.InstanceId!;float y=222+row++*48;
            UiButton(DawnText.Format("TuningInstance",_catalog.Items[item.ItemId].Name,item.Metadata?.Durability??100,item.Metadata?.MaxDurability??100),220,y,370,()=>_tuningTarget=instance,item.Metadata?.TuningId=="dawn.tuning.none");
        }
        var target=candidates.FirstOrDefault(i=>i.InstanceId==_tuningTarget);
        if(target is not null)
        {
            bool wing=target.ItemId=="dawn.glider";
            UiTextBlock(DawnText.Get(wing?"FireTuningDetails":"EarthTuningDetails"),625,224,410,1,DawnCanvas.Amber,10);
            UiButton(DawnText.Get("ConfirmTuning"),625,450,410,()=>{ReportUiAction(wing?_sim.TryTuneGliderWithFire(target.InstanceId):_sim.TryTunePackedDeviceWithEarth(target.InstanceId!));_tuningTarget=null;});
        }
        UiButton(DawnText.Get("PreviousPage"),220,555,175,()=>_tuningPage--,_tuningPage>0);
        UiButton(DawnText.Get("NextPage"),415,555,175,()=>_tuningPage++,_tuningPage<pages-1);
        UiButton(DawnText.Get("BackToDevice"),625,555,410,()=>SetOverlay("device"));
    }
    private void DrawProduction()
    {
        UiTextBlock(DawnText.Get("ProductionDescription"),220,150,840,1,DawnCanvas.Muted,2);
        var devices=_sim.State.Devices.Values.OrderBy(d=>d.Id,StringComparer.Ordinal).ToList();
        int pages=Math.Max(1,(devices.Count+5)/6);_productionPage=Math.Clamp(_productionPage,0,pages-1);
        if(devices.Count==0)_canvas.Text(DawnText.Get("NoDevicesYet"),220,215,.95f,DawnCanvas.Muted);
        int row=0;foreach(var device in devices.Skip(_productionPage*6).Take(6))
        {
            var type=_catalog.Devices[device.TypeId];
            float y=200+row++*56;
            _canvas.Text(FitUiText(DawnText.Format("ProductionLocatedRow",type.Name,device.X,device.Y,DawnText.Get("Status_"+device.Status),device.Last60SecondsOutput,device.Last60SecondsEnergy),840),220,y,1);
            _canvas.Text(FitUiText(DevicePowerSummary(device),840),220,y+23,1,DawnCanvas.Muted);
        }
        DrawPages(_productionPage,pages,550,p=>_productionPage=p);
        _canvas.Text(DawnText.Format("AutomatedPlateCount",_sim.EventCount("automation","dawn.copper_plate")),220,605,.9f,DawnCanvas.Amber);
    }
    private void DrawLinks()
    {
        UiTextBlock(DawnText.Get("LogisticsWindowHelp"),220,150,840,1,DawnCanvas.Muted,2);
        UiButton(DawnText.Get("BeginLinking"),760,180,280,()=>{_linkingMode=true;_linkSource=null;SetOverlay("");});
        var links=_sim.State.Links.Values.OrderBy(l=>l.Id,StringComparer.Ordinal).ToList();
        int pages=Math.Max(1,(links.Count+3)/4);_linksPage=Math.Clamp(_linksPage,0,pages-1);
        if(links.Count==0)_canvas.Text(DawnText.Get("NoLinksYet"),220,245,.95f,DawnCanvas.Muted);
        int row=0;foreach(var link in links.Skip(_linksPage*4).Take(4))
        {
            string id=link.Id;float y=242+row++*70;
            UiTextBlock(DawnText.Format("LinkRoute",DeviceLocation(link.SourceId),DeviceLocation(link.TargetId)),220,y,520,1,maxLines:2);
            _canvas.Text(FitUiText(DawnText.Format("LinkBuffer",_catalog.Items[link.ItemId].Name,link.Buffer.Amount),520),220,y+43,1,link.Buffer.Amount==64?DawnCanvas.Amber:DawnCanvas.Muted);
            UiButton(DawnText.Get("TakeBuffer"),760,y+10,130,()=>ReportUiAction(_sim.TryTakeLinkBuffer(id)),link.Buffer.Amount>0);
            UiButton(DawnText.Get("Remove"),910,y+10,130,()=>ReportUiAction(_sim.TryDismantleLink(id)));
        }
        DrawPages(_linksPage,pages,552,p=>_linksPage=p);
    }
    private void DrawPages(int page,int pages,float y,Action<int> change)
    {
        UiButton(DawnText.Get("PreviousPage"),220,y,180,()=>change(page-1),page>0);
        _canvas.Text(DawnText.Format("Page",page+1,pages),435,y+12,.9f);
        UiButton(DawnText.Get("NextPage"),600,y,180,()=>change(page+1),page<pages-1);
    }
    private string DeviceLocation(string id)
    {
        var device=_sim.State.Devices[id];
        return DawnText.Format("DeviceLocation",_catalog.Devices[device.TypeId].Name,device.X,device.Y);
    }
    private string DevicePowerSummary(DawnDeviceState device)
    {
        var pool=_sim.State.EnergyPools.GetValueOrDefault(device.AreaId);
        if(device.TypeId=="dawn.device.chest")return DawnText.Get("StorageNoPower");
        if(device.TypeId=="dawn.device.spirit_collector")return DawnText.Format("CollectorSupply",_catalog.Regions[device.RegionId].EnergySupplyPerSecond,pool?.Stored??0,pool?.SupplyPerSecond??0);
        if(device.RecipeId is null)return DawnText.Get("SelectRecipeFirst");
        double power=_catalog.Recipes[device.RecipeId].EnergyPerSecond;
        if(power<=0)return DawnText.Get("FuelNoPower");
        var type=_catalog.Devices[device.TypeId];double x=device.X+type.Width*.5,y=device.Y+type.Height*.5;
        bool covered=_sim.State.Devices.Values.Any(t=>
        {
            if(t.TypeId!="dawn.device.spirit_collector"||t.AreaId!=device.AreaId||t.Durability<=0)return false;
            var tower=_catalog.Devices[t.TypeId];double dx=t.X+tower.Width*.5-x,dy=t.Y+tower.Height*.5-y;
            return dx*dx+dy*dy<=DawnSimulation.CollectorRadius*DawnSimulation.CollectorRadius;
        });
        return covered?DawnText.Format("DevicePowerCovered",power,pool?.Stored??0,pool?.SupplyPerSecond??0,pool?.DemandPerSecond??0):DawnText.Format("DevicePowerUncovered",DawnSimulation.CollectorRadius);
    }
    private long ChestUsedSlots(DawnDeviceState chest)=>chest.ChestStock.Sum(p=>(p.Value.Amount+_catalog.Items[p.Key].StackLimit-1)/_catalog.Items[p.Key].StackLimit);
    private static string QuantityLabel(long quantity)=>quantity==long.MaxValue?DawnText.Get("QuantityAll"):quantity.ToString();
    private void DepositChest(DawnDeviceState chest,string itemId)
    {
        long owned=_sim.Inventory.Count(itemId),stock=chest.ChestStock.GetValueOrDefault(itemId)?.Amount??0;
        int limit=_catalog.Items[itemId].StackLimit;
        long tail=stock%limit==0?0:limit-stock%limit;
        long space=Math.Max(0,(24-ChestUsedSlots(chest))*limit+tail);
        if(space==0){Toast(DawnText.Get("StorageChestFull"));_audio.Play(DawnAudioCue.Error);return;}
        long requested=Math.Min(_storageTransfer,owned),amount=Math.Min(space,requested);
        var result=_sim.TryFeedDevice(chest.Id,itemId,amount);
        ReportUiAction(result,DawnText.Format(amount<requested?"StorageDepositedPartial":"StorageDeposited",_catalog.Items[itemId].Name,result.Amount));
    }
    private void DrawMap()
    {
        foreach(var anchor in State.DawnMapAnchors.All.Where(p=>!p.Key.StartsWith("home.")||p.Key is "home.workshop" or "home.takeoff"))
        {
            var a=anchor.Value;float x=250+(float)(a.X+35)*3.6f,y=300+(float)a.Y*5;
            string label=DawnText.Get(anchor.Key switch
            {
                "cave.wake"=>"MapCaveEntrance",
                "cave.side_door"=>"MapSealedSideDoor",
                "home.takeoff"=>"MapMainTakeoff",
                _=>"Region_"+a.RegionId
            });
            float labelX=x+12,labelY=y-3;
            if(anchor.Key=="cave.side_door")
            {
                // Only the caption moves: both nearby cave markers retain their real coordinates.
                labelX=x-68;labelY=y-32;
                float labelRight=labelX+UiTextWidth(label),elbowY=labelY+16;
                _canvas.Box(x+3,elbowY,1,y+4-elbowY,DawnCanvas.Muted,.009f);
                _canvas.Box(labelRight,elbowY,x+4-labelRight,1,DawnCanvas.Muted,.009f);
            }
            _canvas.Box(x,y,8,8,DawnCanvas.Jade,.01f);
            _canvas.Text(label,labelX,labelY,.85f,depth:.008f);
        }
        _canvas.Box(250+(Position.X+35)*3.6f,300+Position.Y*5,10,10,DawnCanvas.Amber,.005f);
        _canvas.Text(DawnText.Get("MapHelp"),220,565,1,DawnCanvas.Muted,.01f);
    }
    private void DrawWorldMarkers(DawnHudVisibility hud)
    {
        foreach(var device in _sim.State.Devices.Values)
        {
            var type=_catalog.Devices[device.TypeId];
            // Device art extends up to one world unit above its footprint. Anchor
            // the caption above that area, and measure the actual localized text.
            vec2 p=Project(device.X+type.Width*.5,device.Y-1);
            float labelWidth=UiTextWidth(type.Name,.75f),labelX=p.X-labelWidth*.5f,labelY=p.Y-20;
            if(!DawnHudLayout.DeviceLabelAvoidsHud(labelX,labelY,labelWidth,hud))
                // The art is bottom-anchored at Y+Height. Try below it rather
                // than covering a fixed HUD panel or the device artwork.
                labelY=Project(device.X+type.Width*.5,device.Y+type.Height).Y+4;
            if(DawnHudLayout.DeviceLabelAvoidsHud(labelX,labelY,labelWidth,hud))
            {
                _canvas.Box(labelX-4,labelY-2,labelWidth+8,20,new col(15,29,33,224),.045f);
                _canvas.Text(type.Name,labelX,labelY,.75f,DawnCanvas.Ink,.04f);
            }
            if(!_linkingMode)continue;
            var input=Project(device.X,device.Y+type.Height*.5);var output=Project(device.X+type.Width,device.Y+type.Height*.5);
            _canvas.Box(input.X-5,input.Y-5,10,10,DawnCanvas.Amber,.04f);_canvas.Box(output.X-5,output.Y-5,10,10,DawnCanvas.Jade,.04f);
        }
        foreach(var link in _sim.State.Links.Values)
        {
            var path=FindLinkPath(link.SourceId,link.TargetId);if(path is null)continue;
            Color color=link.Buffer.Amount>=64?new Color(225,95,78):link.Buffer.Amount>48?DawnCanvas.Amber:DawnCanvas.Jade;
            foreach(var point in path){vec2 p=Project(point.X,point.Y);_canvas.Box(p.X-2,p.Y-2,4,4,color,.045f);}
        }
        foreach(var enemy in _save.EnemyStates.Values.Where(e=>!e.Defeated))
        {
            vec2 p=Project(enemy.X,enemy.Y-1.5);bool guardian=enemy.TypeId=="dawn.enemy.guardian";
            _canvas.Box(p.X-24,p.Y,48,5,new Color(35,20,20),.04f);_canvas.Box(p.X-24,p.Y,48*(float)(enemy.HP/(guardian?180:30)),5,new Color(210,95,74),.03f);
            if(_brains.TryGetValue(enemy.Id,out var brain)&&brain.Phase=="windup")_canvas.Text(DawnText.Get("Danger"),p.X-24,p.Y-24,1,DawnCanvas.Amber,.03f);
        }
        if(_gatherNode is not null&&_save.ResourceNodes.TryGetValue(_gatherNode,out var node))
        {vec2 p=Project(node.X,node.Y);_canvas.Box(p.X-24,p.Y+8,(float)_gatherProgress*48,5,DawnCanvas.Jade,.03f);}
    }
}
