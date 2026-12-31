using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private record Command(Rectangle Rect, string Label, Action Run, bool Enabled);
    private readonly List<Command> commands=new();

    private int fitting=-1;
    private bool ReadyToInstall=>fitting>=0&&!ModEntry.TransferPending&&ModEntry.RefitBlocker(Player,fitting)==null;
    private static Rectangle YardSlot(int i)=>new(32+i%4*226,82+i/4*201,216,188);
    private void Actions()
    {
        if(view is View.Chart or View.Deck or View.Tank)menuState=MenuState();
        commands.Clear();
        void Add(int x,int y,int w,string title,Action run,bool enabled=true) =>
            commands.Add(new(new Rectangle(x,y,w,42),title,run,enabled));
        void BackButton() => Add(780,505,144,"Back",Back);
        switch (view)
        {
            case View.Deck:
                void Tile(string title,Action run,bool enabled=true)
                {
                    int i=commands.Count;
                    commands.Add(new(new(730+i%2*184,90+i/2*112,176,103),title,run,enabled));
                }
                Tile("Chart",OpenChart);
                Tile("Depth",Cast,!Departing);
                Tile("Shipyard",()=>Go(View.Yard));
                Tile("Field log",()=>Go(View.Log));
                Tile("Livewell",()=>Go(View.Tank),Has(2));
                Tile("Specialize",()=>Go(View.Career),Rank>=20);
                commands.Add(new(new(28,552,222,62),Departing?"Leave ship":"Return to port",Ashore,Departing||ModEntry.OnShip(Player)));
                commands.Add(new(new(450,552,250,62),ModEntry.SteadyDeck?"Boat motion: Off":"Boat motion: Low",()=>{
                    ModEntry.SteadyDeck=!ModEntry.SteadyDeck;
                    Actions();
                },true));
                commands.Add(new(new(730,552,360,62),Player.Items.Any(i=>i is StardewValley.Tools.FishingRod)?"Fish on deck":"Go to deck",FishFromDeck,true));
                void Extra(string title,Action run)=>Add(730,433+(commands.Count-9)*53,360,title,run);
                if(last>=0 && Count(last)>0)Extra("Release one",()=>Go(View.Release));
                if(!Departing&&Rank>=19 && Here.Wreck && Read("salvage")!=day.ToString())Extra("Salvage",Rescue);
                if(!Departing&&Rank>=20 && track<3 && index==track+1)
                    Extra("Track wake",()=>{track++;Write("wakeTrip",ModEntry.Trip.Id);Write("wakeCount",track);ObserveRegion();Go(View.Deck,"Follow the next wake on the chart.");});
                break;
            case View.Chart:
                ChartActions();
                break;
            case View.Yard:
                for (int i=0;i<Sea.Parts.Length;i++)
                {
                    int part=i;
                    var gear=Sea.Parts[i];
                    commands.Add(new(YardSlot(i),gear.Name,()=>{
                        fitting=part;selected=ReadyToInstall?7:part;Actions();
                    },true));
                }
                if(fitting>=0)
                    Add(374,599,368,$"Install {Sea.Parts[fitting].Name}   {Sea.Parts[fitting].Cost:N0}g",()=>Buy(fitting),ReadyToInstall);
                Add(780,599,144,"Back",Back);
                break;
            case View.Log:
                Add(36,505,156,page==0?"Next  >":"<  Previous",()=>{page=1-page;Actions();});
                Add(565,505,195,"Lure guide",OpenGuide);
                BackButton();
                break;
            case View.Cast:
                Add(710,396,190,Player.Items.Any(i=>i is StardewValley.Tools.FishingRod)?"Fish on deck":"Go to deck",FishFromDeck);
                Add(710,450,190,"Back",Back);
                sonarControls=Has(3);
                if(sonarControls)
                {
                    Add(38,527,54,"Prev",()=>CycleTarget(-1));
                    Add(329,527,54,"Next",()=>CycleTarget(1));
                    Add(720,527,180,"Set best",SetBest);
                }
                break;
            case View.Release:
                Add(245,360,215,"Keep",Back);
                Add(495,360,215,"Release",Release);
                break;
            case View.Tank:
                if(Pair>=0)
                {
                    Add(559,222,314,Attracting?"Turn lure off":"Turn lure on",()=>{
                        Write("chum",Attracting?"off":"on");
                        notice="";
                        Actions();
                    },Predator()!=null);
                    Add(559,422,314,"Take young fish",Tank,NightsLeft==0);
                    Add(90,422,316,"Take both parents",ReturnPair,NightsLeft!=0);
                }
                else
                {
                    for(int i=0;i<15;i++)
                    {
                        int species=i;
                        commands.Add(new(new Rectangle(532+i%5*74,166+i/5*74,68,68),Sea.Species[i].Name,
                            ()=>{pairIndex=Array.IndexOf(Pairs,species);notice="";},Count(i)>=2));
                    }
                    Add(90,422,316,"Put 2 in livewell",Tank,SelectedPair>=0);
                }
                Add(565,505,195,"Lure guide",OpenGuide);
                BackButton();
                break;
            case View.Guide:
                for(int i=0;i<15;i++)
                {
                    int species=i;
                    commands.Add(new(new(46+i%5*76,152+i/5*74,70,68),Sea.Species[i].Name,()=>guideFish=species,true));
                }
                BackButton();
                break;
            case View.Career:
                if (Career!=null && Spec=="")
                {
                    string[] names=Career=="biology"?new[]{"Naturalist","Oceanographer"}:new[]{"Hunter","Captain"};
                    for (int i=0;i<2;i++)
                    {
                        string choice=names[i];
                        commands.Add(new(new(62+i*430,132,406,280),choice,()=>{Write("specialty",choice);Go(View.Career);},true));
                    }
                }
                BackButton();
                break;
        }
        selected=Math.Min(selected,commands.Count-1);
        if(selected>=0&&!commands[selected].Enabled)Move(1);
    }

    private void Back()
    {
        if(view==View.Guide){Go(guideFrom);return;}
        if (view==View.Deck) {exitThisMenu();}
        else Go(View.Deck);
    }
    private void Move(int dir)
    {
        for (int i=0;i<commands.Count;i++)
        {
            selected=(selected+commands.Count+dir)%commands.Count;
            if (commands[selected].Enabled) break;
        }
    }
    private bool Navigate(int dx,int dy)
    {
        if(view is not (View.Deck or View.Yard or View.Tank or View.Guide))return false;
        var origin=commands[selected].Rect.Center;
        int best=int.MaxValue,next=selected;
        for(int i=0;i<commands.Count;i++)
        {
            if(!commands[i].Enabled)continue;
            var delta=commands[i].Rect.Center-origin;
            int along=delta.X*dx+delta.Y*dy;
            int across=Math.Abs(delta.Y*dx-delta.X*dy);
            if(along<=0||along+across*2>=best)continue;
            next=i;
            best=along+across*2;
        }
        selected=next;
        if(view==View.Yard&&next<7&&fitting>=0&&fitting!=next)
        {
            fitting=-1;
            Actions();
        }
        if(view==View.Guide&&selected<15)guideFish=selected;
        var r=commands[next].Rect;
        var pt=R(r.X+10,r.Y+10,1,1).Location;
        Game1.setMousePosition(pt.X,pt.Y);
        return true;
    }
    private void Accept()
    {
        if (commands.Count>selected && commands[selected].Enabled) commands[selected].Run();
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var p=Local(x,y);
        if(view==View.Chart)
        {
            if(MaxFirst>0&&ModEntry.RouteUnlocked(DestinationArea)&&ScrollTrack.Contains(p))
            {
                if(Thumb.Contains(p)){draggingList=true;dragOffset=p.Y-Thumb.Y;}
                else ScrollList(firstFish+(p.Y<Thumb.Y?-PageSize:PageSize));
                return;
            }
            int hit=ChartHit(p);
            if(hit>=0){selected=hit;Accept();}
            return;
        }
        for (int i=0;i<commands.Count;i++)
            if (commands[i].Rect.Contains(p)) { selected=i; Accept(); return; }
        if(view==View.Cast&&Has(3))
        {
            foreach(var echo in echoes)
                if(echo.Bounds.Contains(p)&&CanScan(echo.Lane)){trackedLane=echo.Lane;return;}
        }
        if(view==View.Cast&&new Rectangle(34,94,640,390).Contains(p))
        {
            draggingDepth=true;
            SetLine(p.Y);
        }
        if(view==View.Deck && p.X is >=28 and <700 && p.Y is >=438 and <534 && !Departing)
        {
            var entry=Pool[(p.X-28)*Pool.Length/672];
            if(entry.Active&&entry.Depth<=MaxDepth){SelectDepth(entry.Depth);notice="";}
            else notice=entry.Active?"Beyond your line limit.":entry.Rule;
            return;
        }
        if (view==View.Deck && p.Y is >188 and <341 && p.X is >28 and <700)
        {
            p.X+=116;
            if (p.X is >=196 and <=375) OpenChart();
            else if (!Departing && Has(2) && p.X is >=552 and <=608) Go(View.Tank);
            else if (!Departing && Has(5) && p.X is >=610 and <=666) Cast();
            else deckX=Math.Clamp(p.X,385,637);
        }
    }
    public override void receiveKeyPress(Keys key)
    {
        if(view==View.Chart)
        {
            switch(key)
            {
                case Keys.Left: StepRegion(-1);return;
                case Keys.Right: StepRegion(1);return;
                case Keys.Up: StepFish(-1);return;
                case Keys.Down: StepFish(1);return;
                case Keys.Enter: case Keys.Space: ConfirmCourse();return;
            }
        }
        if(view==View.Cast&&Has(3))
        {
            if(key==Keys.Q||key==Keys.E){CycleTarget(key==Keys.Q?-1:1);return;}
            if(key==Keys.X){SetBest();return;}
        }
        if(key==Keys.Left&&Navigate(-1,0)||key==Keys.Right&&Navigate(1,0)
            ||key==Keys.Up&&Navigate(0,-1)||key==Keys.Down&&Navigate(0,1))return;
        if (key==Keys.Escape) Back();
        else if (key is Keys.Enter or Keys.Space) Accept();
        else if (key==Keys.Tab || (view!=View.Cast && key==Keys.Down) || key==Keys.Right) Move(1);
        else if ((view!=View.Cast && key==Keys.Up) || key==Keys.Left) Move(-1);
    }
    public override void receiveGamePadButton(Buttons button)
    {
        if(view==View.Chart)
        {
            switch(button)
            {
                case Buttons.DPadLeft: case Buttons.LeftShoulder: StepRegion(-1);return;
                case Buttons.DPadRight: case Buttons.RightShoulder: StepRegion(1);return;
                case Buttons.DPadUp: StepFish(-1);return;
                case Buttons.DPadDown: StepFish(1);return;
                case Buttons.A: ConfirmCourse();return;
                case Buttons.Y: Ashore();return;
            }
        }
        if(view==View.Cast)
        {
            if(button is Buttons.DPadUp or Buttons.DPadDown)return; // held depth, not focus
            if(Has(3))
            {
                if(button is Buttons.LeftShoulder or Buttons.RightShoulder)
                {CycleTarget(button==Buttons.LeftShoulder?-1:1);return;}
                if(button==Buttons.X){SetBest();return;}
            }
        }
        if(button==Buttons.DPadLeft&&Navigate(-1,0)||button==Buttons.DPadRight&&Navigate(1,0)
            ||button==Buttons.DPadUp&&Navigate(0,-1)||button==Buttons.DPadDown&&Navigate(0,1))return;
        switch (button)
        {
            case Buttons.B: Back(); break;
            case Buttons.A: Accept(); break;
            case Buttons.DPadDown: case Buttons.DPadRight: case Buttons.RightShoulder: Move(1); break;
            case Buttons.DPadUp: case Buttons.DPadLeft: case Buttons.LeftShoulder: Move(-1); break;
        }
    }
}
