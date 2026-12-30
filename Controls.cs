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
        commands.Clear();
        void Add(int x,int y,int w,string title,Action run,bool enabled=true) =>
            commands.Add(new(new Rectangle(x,y,w,42),title,run,enabled));
        void BackButton() => Add(780,505,144,"Back",Back);
        switch (view)
        {
            case View.Deck:
                Add(36,389,165,"Depth",Cast);
                Add(216,389,165,"Chart",OpenChart);
                Add(396,389,165,"Shipyard",()=>Go(View.Yard));
                Add(576,389,165,"Field log",()=>Go(View.Log));
                Add(756,389,165,"Return crew",Ashore);
                if(last>=0 && Count(last)>0) Add(756,445,165,"Release one",()=>Go(View.Release));
                if (Has(2)) Add(36,445,165,"Livewell",()=>Go(View.Tank));
                if (Here.Wreck && Read("salvage")!=day.ToString()) Add(216,445,165,"Salvage",Rescue);
                if (Rank>=20)
                {
                    Add(396,445,165,"Specialize",()=>Go(View.Career));
                    if (track<3 && index==(track+1)*3+Trail)
                        Add(576,445,165,"Track wake",()=>{track++;Go(View.Deck,"Follow the next wake on the chart.");});
                }
                Add(722,505,199,ModEntry.SteadyDeck?"Boat motion: Off":"Boat motion: Low",()=>{
                    ModEntry.SteadyDeck=!ModEntry.SteadyDeck;
                    Actions();
                });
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
        if (view==View.Deck && p.Y is >132 and <285)
        {
            if (p.X is >=196 and <=375) OpenChart();
            else if (Has(2) && p.X is >=552 and <=608) Go(View.Tank);
            else if (Has(5) && p.X is >=610 and <=666) Cast();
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
                case Keys.Up: StepSite(-1);return;
                case Keys.Down: StepSite(1);return;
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
                case Buttons.DPadUp: StepSite(-1);return;
                case Buttons.DPadDown: StepSite(1);return;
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
