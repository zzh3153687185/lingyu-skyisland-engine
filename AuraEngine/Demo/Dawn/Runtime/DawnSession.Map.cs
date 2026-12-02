using System.Collections.Generic;
using System;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    private readonly record struct SurveyStrip(int X,int Y,int Width,bool Copper);
    private readonly List<SurveyStrip> _survey=BuildSurvey();

    private static List<SurveyStrip> BuildSurvey()
    {
        var strips=new List<SurveyStrip>();
        for(int y=DawnMap.NorthLimit;y<DawnMap.SouthLimit;y++)
        {
            for(int x=DawnMap.WestLimit;x<DawnMap.EastLimit;)
            {
                if(!DawnMap.IsGround(x+.5,y+.5)){x++;continue;}
                int start=x;
                bool ore=DawnMap.CopperDeposit(x,y);
                do { x++; } while(x<DawnMap.EastLimit && DawnMap.IsGround(x+.5,y+.5) && DawnMap.CopperDeposit(x,y)==ore);
                strips.Add(new(start,y,x-start,ore));
            }
        }
        return strips;
    }
    private void DrawMap()
    {
        // One world unit is three logical pixels at 1280x720. Include the
        // western shelves and both destinations in the same navigable survey.
        const int tile=3, originX=506, originY=264;
        var sea=new col(21,43,48);
        var grid=new col(32,56,59);
        var shore=new col(42,71,66);
        var land=new col(95,133,100);
        var copper=new col(209,151,91);
        _canvas.Box(216,155,848,374,sea,.020f);
        for(int x=originX-9*30;x<1064;x+=30)_canvas.Box(x,155,1,374,grid,.019f);
        for(int y=originY-3*30;y<529;y+=30)_canvas.Box(216,y,848,1,grid,.019f);

        foreach(var band in _survey)
        {
            int x=originX+band.X*tile, y=originY+band.Y*tile, width=band.Width*tile;
            _canvas.Box(x,y+3,width,tile,shore,.018f);
            _canvas.Box(x,y,width,tile,band.Copper?copper:land,.016f);
        }

        // Fixed callout berths keep nearby locations identifiable, especially
        // the sealed side door and the main entrance only five cells apart.
        void Callout(double x,double y,string key,int labelX,int labelY,col color)
        {
            float markX=originX+(float)x*tile, markY=originY+(float)y*tile;
            string text=DawnText.Get(key);
            float width=UiTextWidth(text)+12;
            float nearest=Math.Clamp(markX,labelX,labelX+width);
            float elbowY=labelY+11;
            _canvas.Box(markX,Math.Min(elbowY,markY),1,Math.Abs(elbowY-markY)+1,color,.012f);
            _canvas.Box(Math.Min(markX,nearest),elbowY,Math.Abs(nearest-markX)+1,1,color,.012f);
            _canvas.Box(labelX,labelY,width,22,sea,.011f);
            _canvas.Box(labelX,labelY,2,22,color,.010f);
            _canvas.Text(text,labelX+6,labelY+2,1,DawnCanvas.Ink,.008f);
            _canvas.Box(markX-3,markY-3,7,7,sea,.010f);
            _canvas.Box(markX-2,markY-2,5,5,color,.009f);
        }
        void Anchor(string id,string key,int x,int y)
        {
            var a=State.DawnMapAnchors.Get(id);
            Callout(a.X,a.Y,key,x,y,DawnCanvas.Jade);
        }
        Anchor("cave.side_door","MapSealedSideDoor",338,176);
        Anchor("cave.wake","MapCaveEntrance",456,185);
        Anchor("home.workshop","Region_dawn.homestead",505,285);
        Anchor("home.takeoff","MapMainTakeoff",585,273);
        Anchor("ridge.landing","Region_dawn.ridge",706,244);
        Anchor("relic.entrance","Region_dawn.relic",577,169);
        Anchor("xuanhuang.gate","Region_xuanhuang.arrival",927,290);
        Callout(3,15,"Region_dawn.orefield",531,342,copper);
        if (_save.WestTerraces)
        {
            Callout(-46,15,"MapWestTrail",253,312,land);
            Callout(-36,43,"MapTerraceMine",276,419,copper);
        }
        float playerX=originX+Position.X*tile, playerY=originY+Position.Y*tile;
        _canvas.Box(playerX-4,playerY-4,9,9,sea,.005f);
        _canvas.Box(playerX-2,playerY-2,5,5,DawnCanvas.Amber,.004f);
        _canvas.Box(216,478,848,1,grid,.011f);
        _canvas.Box(236,501,10*tile,2,DawnCanvas.Muted,.01f);
        _canvas.Box(236,495,2,8,DawnCanvas.Muted,.01f);
        _canvas.Box(236+10*tile-2,495,2,8,DawnCanvas.Muted,.01f);
        _canvas.Text(DawnText.Get("SurveyScale"),278,487,1,DawnCanvas.Muted,.01f);
        _canvas.Box(785,496,8,8,DawnCanvas.Amber,.01f);
        _canvas.Text(DawnText.Get("MapYouAreHere"),801,486,1,DawnCanvas.Ink,.008f);
        _canvas.Box(927,494,12,12,copper,.01f);
        _canvas.Text(DawnText.Get("SurveyCopperLegend"),946,486,1,DawnCanvas.Ink,.008f);
        _canvas.Text(DawnText.Get("MapHelp"),220,565,1,DawnCanvas.Muted,.01f);
    }
}
