using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed partial class Voyage : IClickableMenu
{
    private enum View { Deck, Chart, Yard, Log, Cast, Reel, Career, Tank, Landed }
    private View view;
    private readonly IValleySkills api;
    private readonly IModHelper helper;
    private readonly Texture2D icons, sea, boat, equipment;
    private readonly Site[] sites;
    private readonly int day;
    private int pairIndex;
    private int index, selected, region, page, hooked, stage, track, pose=2;
    private float clock, depth, deckX=430;
    private string notice = "";
    private Fight fight = new();
    private Farmer Player => Game1.player;
    private Site Here => sites[index];
    private int Rank => api.GetLevel("Fishing");
    private string? Career => api.GetChoice("Fishing",15);
    private string Read(string key) => Player.modData.TryGetValue(Sea.Key+key,out var s) ? s : "";
    private void Write(string key, object value) => Player.modData[Sea.Key+key]=value.ToString()!;
    private bool Has(int part) => Read("part"+part)=="1";
    private string Spec => Read("specialty");
    private int Current => CurrentAt(Here);
    private int CurrentAt(Site site) => Math.Max(0,site.Current+(Game1.isRaining?1:0)-(Has(1)?1:0));
    private int MaxDepth => Math.Min(Floor,Sea.Limit(Rank,Has(5)));
    private bool DeepShelf => Here.Area==2 && Has(5);
    private int Floor => DeepShelf ? 160 : Sea.Floors[Here.Area];
    private bool Visible(int lane) => lane switch {
        3 => Giant, 5 => Spec=="Oceanographer", 6 => DeepShelf, _ => true
    };
    private int Boss => Game1.currentSeason is "spring" or "summer" ? 15 : 16;
    private int Trail => (track+day+(int)(Game1.uniqueIDForThisGame%3))%3;
    private bool Giant => Rank>=20 && track==3 && index==12+Trail && Read("giant")!=day.ToString();
    private int Bait => Boss==15 ? 7 : 10;
    private int BaitCost => Spec=="Hunter" ? 0 : 1;
    private int Energy(Site site) => (4+2*CurrentAt(site))/(Has(0)?2:1);
    private bool Give(int id) => Player.addItemToInventoryBool(ItemRegistry.Create("(O)"+Sea.Id(id)));
    private int Count(int id) => Player.Items.CountId("(O)"+Sea.Id(id));
    private void Consume(int id,int amount) => Player.Items.ReduceId("(O)"+Sea.Id(id),amount);

    internal Voyage(IValleySkills api, IModHelper helper)
    {
        this.api=api;
        this.helper=helper;
        icons=helper.ModContent.Load<Texture2D>("assets/catch.png");
        sea=helper.ModContent.Load<Texture2D>("assets/sea.png");
        equipment=helper.ModContent.Load<Texture2D>("assets/gear.png");
        boat=helper.ModContent.Load<Texture2D>("assets/boat.png");
        day=(int)Game1.stats.DaysPlayed;
        sites=Sea.Chart((long)Game1.uniqueIDForThisGame,day);
        Layout();
        Go(View.Deck,"Welcome aboard! Choose Chart to sail or Cast to fish.");
    }

    private void Go(View target,string message="")
    {
        view=target;
        selected=0;
        notice=message;
        Actions();
    }

    private void Sail(int destination)
    {
        var site=sites[destination];
        if (Rank<Sea.Gates[site.Area] || destination==index) return;
        int cost=Energy(site);
        if (Player.Stamina<=cost) { notice="Too tired to sail."; return; }
        Player.Stamina-=cost;
        index=destination;
        string result="Arrived at "+Sea.Areas[Here.Area]+".";
        if (Has(4) && Read("net"+index)!=day.ToString())
        {
            int n=0;
            while (n<(Spec=="Captain"?2:1) && Give(0)) n++;
            if (n>0) Write("net"+index,day);
            result+=n==0 ? " Backpack full. Net empty." : $" Netted {n} minnow(s).";
        }
        Go(View.Deck,result);
    }

    private void Buy(int part)
    {
        var gear=Sea.Parts[part];
        if (Has(part) || Rank<gear.Rank) return;
        if (Player.Money<gear.Cost) { notice="Not enough gold."; return; }
        Player.Money-=gear.Cost;
        Write("part"+part,1);
        Go(View.Yard,gear.Name+" installed.");
    }

    private int[] Pairs => Enumerable.Range(0,15).Where(i=>Count(i)>=2).ToArray();
    private int SelectedPair => Pairs.Length==0 ? -1 : Pairs[pairIndex%Pairs.Length];

    private void Tank()
    {
        if (!Has(2)) return;
        if (!int.TryParse(Read("pair"),out int id))
        {
            id=SelectedPair;
            if (id<0) { notice="Bring two matching offshore fish."; return; }
            Consume(id,2);
            Write("pair",id);
            Write("spawn",day+(Spec=="Naturalist"?1:3));
            Go(View.Tank,"Pair settled in.");
        }
        else if (day>=int.Parse(Read("spawn")))
        {
            if (!Give(id)) { notice="Backpack full."; return; }
            Write("spawn",day+(Spec=="Naturalist"?1:3));
            Go(View.Tank,"Collected one offspring.");
        }
    }

    private void Rescue()
    {
        if (!Here.Wreck || Rank<19 || Read("salvage")==day.ToString()) return;
        if (!Give(17)) { notice="Backpack full."; return; }
        Write("salvage",day);
        Write("seen17",1);
        Go(View.Deck,"Found a Wreck Medallion!");
    }

    private void Cast()
    {
        if (Player.Stamina<=5) { notice="Rest before another cast."; return; }
        Player.Stamina-=5;
        depth=8;
        Go(View.Cast);
    }

    private int Fish(int lane) => lane switch { 3 => Boss, 5 => Math.Min(14,Here.Area*3+3), 6 => 10, _ => Here.Area*3+(lane==4 ? Here.School : lane) };
    private float LaneDepth(int lane) => lane==3 ? 285 : lane==5 ? Floor*.38f : lane==6 ? 142 : Sea.Depth(Here.Area,lane==4 ? Here.School : lane);
    private float Swim(int lane) => 354 + 214*MathF.Sin(clock*(.75f+.09f*lane+.11f*Current)+Here.Phase+lane*2);
    private int Target()
    {
        int best=-1;
        float distance=float.MaxValue;
        for(int lane=0;lane<7;lane++)
        {
            if (!Visible(lane) || LaneDepth(lane)>MaxDepth) continue;
            float x=Math.Abs(Swim(lane)-354);
            float y=Math.Abs(LaneDepth(lane)-depth)/Floor;
            if (x>(Has(6) && Here.Area>=3 ? 128 : 85) || y>.075f) continue;
            float score=x+y*600;
            if (score<distance) { best=lane; distance=score; }
        }
        return best;
    }

    private void Hook()
    {
        int lane=Target();
        if (lane<0) { notice="Wait for a fish inside the lure box."; return; }
        hooked=Fish(lane);
        if (hooked>=15 && BaitCost>0)
        {
            if (Count(Bait)==0) { notice="Bring a "+Sea.Species[Bait].Name+" for bait."; return; }
            Consume(Bait,1);
        }
        stage=1;
        fight=new Fight();
        Go(View.Reel);
    }

    private void Land(bool release)
    {
        if (view!=View.Landed) return;
        if (!release && !Give(hooked)) { notice="Backpack full. Release for XP."; return; }
        bool first=Read("seen"+hooked)=="";
        Write("seen"+hooked,1);
        if (hooked>=15) Write("giant",day);
        int xp=(hooked>=15 ? 600 : 80+Here.Area*35+hooked%3*10)+(first?100:0);
        if (Career=="biology") xp+=xp/4;
        if (release) xp+=xp/5;
        Player.gainExperience(1,xp);
        Go(View.Deck,$"{(release?"Released":"Landed")} {Sea.Species[hooked].Name}  +{xp} Fishing XP");
    }

    public override void update(GameTime time)
    {
        base.update(time);
        if ((int)Game1.stats.DaysPlayed!=day || Game1.currentLocation.Name!="Beach") { exitThisMenu(); return; }
        float dt=Math.Min(.05f,(float)time.ElapsedGameTime.TotalSeconds);
        clock+=dt;
        bool Held(params SButton[] keys) => keys.Any(k=>helper.Input.IsDown(k));
        if (view==View.Deck)
        {
            int dir=(Held(SButton.D,SButton.Right,SButton.DPadRight)?1:0)-(Held(SButton.A,SButton.Left,SButton.DPadLeft)?1:0);
            deckX=Math.Clamp(deckX+dir*dt*200,280,690);
            pose=dir<0?3:dir>0?1:2;
        }
        if (view==View.Cast)
        {
            int dir=(Held(SButton.S,SButton.Down,SButton.DPadDown)?1:0)-(Held(SButton.W,SButton.Up,SButton.DPadUp)?1:0);
            depth=Math.Clamp(depth+dir*dt*Floor*.47f,0,MaxDepth);
        }
        if (view!=View.Reel) return;
        bool pull=Held(SButton.Space,SButton.MouseLeft,SButton.ControllerA);
        int result=fight.Step(dt,pull,Here.Area+Current+(hooked>=15?stage:0),Career=="angler",Has(5));
        if (result<0) Go(View.Deck,fight.Tension>=100?"The line snapped!":"The fish escaped.");
        if (result>0)
        {
            if (hooked>=15 && stage<3) { stage++; fight=new Fight(); }
            else Go(View.Landed);
        }
    }
}
