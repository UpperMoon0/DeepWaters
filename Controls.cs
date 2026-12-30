using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private record Command(Rectangle Rect, string Label, Action Run, bool Enabled);
    private readonly List<Command> commands=new();

    private void Actions()
    {
        if(view is View.Chart or View.Deck)menuState=MenuState();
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
                commands.Add(new(new(28,552,222,62),"Return to port",Ashore,ModEntry.AtHelm));
                commands.Add(new(new(450,552,250,62),ModEntry.SteadyDeck?"Boat motion: Off":"Boat motion: Low",()=>{
                    ModEntry.SteadyDeck=!ModEntry.SteadyDeck;
                    Actions();
                },true));
                commands.Add(new(new(730,552,360,62),Departing?"Set course":"Fish on deck",Departing?OpenChart:FishFromDeck,true));
                void Extra(string title,Action run)=>Add(730,433+(commands.Count-9)*53,360,title,run);
                if(last>=0 && Count(last)>0)Extra("Release one",()=>Go(View.Release));
                if(Here.Wreck && Read("salvage")!=day.ToString())Extra("Salvage",Rescue);
                if(Rank>=20 && track<3 && index==track+1)
                    Extra("Track wake",()=>{track++;Go(View.Deck,"Follow the next wake on the chart.");});
                break;
            case View.Chart:
                ChartActions();
                break;
            case View.Yard:
                for (int i=0;i<Sea.Parts.Length;i++)
                {
                    int part=i;
                    var gear=Sea.Parts[i];
                    Add(727,73+i*56,185,Has(i)?"Installed":Rank<gear.Rank?"Fishing "+gear.Rank:gear.Cost+"g",
                        ()=>Buy(part),!Has(i) && Rank>=gear.Rank);
                }
                BackButton();
                break;
            case View.Log:
                Add(36,505,196,page==0?"Next page":"Previous page",()=>page=1-page);
                BackButton();
                break;
            case View.Cast:
                Add(710,396,190,"Fish on deck",FishFromDeck);
                Add(710,450,190,"Back",Back);
                break;
            case View.Release:
                Add(245,360,215,"Keep",Back);
                Add(495,360,215,"Release",Release);
                break;
            case View.Tank:
                if (int.TryParse(Read("pair"),out int pair))
                {
                    Add(265,370,200,"Collect",Tank,day>=int.Parse(Read("spawn")));
                    Add(495,370,200,"Return pair",()=>{
                        var item=ItemRegistry.Create("(O)"+Sea.Id(pair),2);
                        if (!Player.couldInventoryAcceptThisItem(item)) {notice="Make room for two fish.";return;}
                        Player.addItemToInventoryBool(item);
                        Write("pair","");
                        Go(View.Tank,"Pair returned.");
                    });
                }
                else
                {
                    Add(230,370,235,"Stock pair",Tank,SelectedPair>=0);
                    Add(495,370,235,"Next pair",()=>pairIndex=(pairIndex+1)%Pairs.Length,Pairs.Length>1);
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
                        Add(95+i*410,330,355,choice,()=>{Write("specialty",choice);Go(View.Career);});
                    }
                }
                BackButton();
                break;
        }
        if (commands.Count>selected && !commands[selected].Enabled) Move(1);
    }

    private void Back()
    {
        if(view==View.Deck&&Departing){OpenChart();return;}
        if (view==View.Deck) {exitThisMenu();if(Game1.currentLocation.Name=="Beach")Game1.warpFarmer(ModEntry.Boat,24,18,2);}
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
    private void Accept()
    {
        if (commands.Count>selected && commands[selected].Enabled) commands[selected].Run();
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var p=Local(x,y);
        if(view==View.Chart)
        {
            int hit=ChartHit(p);
            if(hit>=0){selected=hit;Accept();}
            return;
        }
        for (int i=0;i<commands.Count;i++)
            if (commands[i].Rect.Contains(p)) { selected=i; Accept(); return; }
        if (view==View.Cast && p.X is >38 and <675)
            depth=Math.Clamp((p.Y-109)*Floor/350f,0,MaxDepth);
        if(view==View.Deck && p.X is >=28 and <700 && p.Y is >=438 and <534 && !Departing)
        {
            var entry=Pool[(p.X-28)*5/672];
            if(entry.Active&&entry.Depth<=MaxDepth){depth=entry.Depth;notice="";}
            else notice=entry.Active?"Beyond your line limit.":entry.Rule;
            return;
        }
        if (view==View.Deck && p.Y is >188 and <341 && p.X is >28 and <700)
        {
            p.X+=116;
            if (p.X is >=196 and <=375) OpenChart();
            else if (Has(2) && p.X is >=552 and <=608) Go(View.Tank);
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
        switch (button)
        {
            case Buttons.B: Back(); break;
            case Buttons.A: Accept(); break;
            case Buttons.DPadDown: case Buttons.DPadRight: case Buttons.RightShoulder: Move(1); break;
            case Buttons.DPadUp: case Buttons.DPadLeft: case Buttons.LeftShoulder: Move(-1); break;
        }
    }
}
