using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed partial class Voyage : IClickableMenu
{
    private enum View { Deck, Chart, Yard, Log, Cast, Career, Tank, Release, Guide }
    private View view;
    private readonly IValleySkills api;
    private readonly IModHelper helper;
    private readonly Texture2D icons, sea, boat, equipment, pennant;
    private readonly Site[] sites;
    private readonly int day;
    private int pairIndex;
    private int index, selected, page, track, pose=2;
    private float clock, depth=8, deckX=487;
    private string notice = "";

    private Farmer Player => Game1.player;
    internal int Region => Here.Area;
    private Site Here => sites[Math.Max(0,index)];
    private int Rank => api.GetLevel("Fishing");
    private string? Career => api.GetChoice("Fishing",15);
    private string Read(string key) => key.StartsWith("part")?ModEntry.Shared(key):Player.modData.TryGetValue(Sea.Key+key,out var s) ? s : "";
    private void Write(string key, object value) => Player.modData[Sea.Key+key]=value.ToString()!;
    private bool Has(int part) => Read("part"+part)=="1";
    private string Spec => Read("specialty");
    private int Current => CurrentAt(Here);
    private int CurrentAt(Site site) => Math.Max(0,site.Current+(Game1.isRaining?1:0)-(Has(1)?1:0));
    private int MaxDepth => Math.Min(Floor,Sea.Limit(Rank,Has(5)));
    private bool DeepShelf => Here.Area==2 && Has(5);
    private int Floor => DeepShelf ? 160 : Sea.Floors[Here.Area];
    private PoolFish[] Pool=>FishingPools.Areas[Here.Area];
    private bool Visible(int lane) => lane switch {
        3=>Giant,4=>false,5=>Spec=="Oceanographer"&&Here.Area<4&&FishingPools.Areas[Here.Area+1][Here.Area==0?1:0].Active,
        6=>DeepShelf,_=>Pool[FishingPools.Row(lane)].Active
    };
    private int Boss => Game1.currentSeason is "spring" or "summer" ? 15 : 16;
    private bool Giant => Rank>=20 && track==3 && index==4 && Read("giant")!=day.ToString();
    private int Bait => Boss==15 ? 7 : 10;
    private int BaitCost => Spec=="Hunter" ? 0 : 1;
    private int Energy(int area)=>ModEntry.Trip.PassageCost(area);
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
        pennant=helper.ModContent.Load<Texture2D>("assets/pennant.png");
        boat=helper.ModContent.Load<Texture2D>("assets/boat.png");
        day=(int)Game1.stats.DaysPlayed;
        sites=Sea.Chart((long)Game1.uniqueIDForThisGame,day);
        var trip=ModEntry.Trip;
        index=trip.Area;
        if(trip.Id!=""&&Read("wakeTrip")==trip.Id&&int.TryParse(Read("wakeCount"),out int n))
            track=Math.Clamp(n,0,3);
        depth=Math.Min(Pool[0].Depth,MaxDepth);
        if(index>=0&&trip.Includes(Player.UniqueMultiplayerID))
        {
            string prefix=trip.Id+"/"+index.ToString(CultureInfo.InvariantCulture)+"/";
            string saved=Read("lineDepth");
            if(saved.StartsWith(prefix,StringComparison.Ordinal)&&
                float.TryParse(saved[prefix.Length..],NumberStyles.Float,CultureInfo.InvariantCulture,out float meters)&&float.IsFinite(meters))
                depth=Math.Clamp(meters,0,MaxDepth);
        }
        Layout();
        Go(View.Deck,index<0?"Docked at Stardew Valley. Use the chart to sail, or fish from the deck.":"Welcome aboard! Choose Chart to sail or Depth to rig your line.");
    }

    // Only the player's selected line setting is durable; actual current
    // drift remains transient. A new trip/region begins with its own default.
    private void SelectDepth(float meters)
    {
        depth=Math.Clamp(meters,0,MaxDepth);
        var trip=ModEntry.Trip;
        if(index<0||trip.Area!=index||!trip.Includes(Player.UniqueMultiplayerID))return;
        string value=trip.Id+"/"+index.ToString(CultureInfo.InvariantCulture)+"/"+depth.ToString("R",CultureInfo.InvariantCulture);
        if(Read("lineDepth")!=value)Write("lineDepth",value);
    }

    private void Go(View target,string message="")
    {
        if(target==View.Chart){destinationSite=Here.Area;aim=-1;firstFish=0;draggingList=false;}
        draggingDepth=false;
        echoes.Clear();
        fitting=-1;
        view=target;
        ObserveMenu();
        Layout();
        selected=0;
        notice=message;
        Actions();
    }

    private sealed record SailingAim(string TripId,int Leg,int Destination,int Row,bool FromChart);
    private readonly Dictionary<string,SailingAim> sailingAims=new();
    private Order? pendingSail;
    private long sailSent,sailRetried;
    private const long SailRetryMs=1000,SailTimeoutMs=5000;

    internal void UpdateSailingRequest()
    {
        if(pendingSail is not {} order)return;
        var trip=ModEntry.Trip;
        var reply=ModEntry.ReadSailReply(Player.UniqueMultiplayerID);
        if(trip.Id==order.Trip&&trip.NavigationRequest==order.Item&&trip.Navigator==Player.UniqueMultiplayerID)
        {pendingSail=null;return;} // accepted even if a reply field was overwritten
        if(reply?.Token==order.Item)
        {
            pendingSail=null;
            if(!reply.Accepted)
            {
                sailingAims.Remove(order.Item);
                notice=reply.Reason;
                Game1.addHUDMessage(new HUDMessage(reply.Reason,2));
            }
            return;
        }
        if(trip.Course is {} plan&&plan.Sailor==Player.UniqueMultiplayerID&&plan.Request.Item==order.Item)
        {sailSent=sailRetried=Environment.TickCount64;return;}
        long now=Environment.TickCount64;
        if(trip.Id!=order.Trip||trip.Leg!=order.Count)
        {pendingSail=null;return;}
        if(now-sailSent>=SailTimeoutMs)
        {
            pendingSail=null;
            notice="No route confirmation. Try again.";
            // Keep this leg's original aim until a matching authoritative
            // acceptance arrives or a different leg supersedes it.
            return;
        }
        if(now-sailRetried>=SailRetryMs)
        {
            sailRetried=now;
            ModEntry.Dispatch(order);
        }
    }

    private void Sail(int destination)
    {
        UpdateSailingRequest();
        if(pendingSail!=null){notice="Waiting for route confirmation.";return;}
        var site=sites[destination];
        if (!ModEntry.RouteUnlocked(site.Area) || destination==index) return;
        int cost=Energy(destination);
        if (Player.Stamina<=cost) { notice=Sea.Tired(cost,index>=0); return; }
        if(!ModEntry.OnShip(Player)){notice="Board the ship first.";return;}
        if(ModEntry.Trip.Course!=null){notice="Another crossing is pending.";return;}
        var trip=ModEntry.Trip;
        bool fromChart=view==View.Chart&&Game1.activeClickableMenu==this&&destinationSite==destination;
        string token=Guid.NewGuid().ToString("N");
        sailingAims[token]=new(trip.Id,trip.Leg+1,destination,fromChart?aim:-1,fromChart);
        pendingSail=ModEntry.CreateSailOrder(destination,token);
        sailSent=sailRetried=Environment.TickCount64;
        ModEntry.Dispatch(pendingSail);
        UpdateSailingRequest();
    }
    internal void SyncSite(int destination)
    {
        if(index==destination||destination<0)return;
        ResetDrift();
        var site=sites[destination];
        index=destination;
        trackedLane=-1;
        // The release bonus belongs to the last catch in the departed region.
        last=-1;
        releaseXp=0;
        var trip=ModEntry.Trip;
        bool steering=trip.Navigator==Player.UniqueMultiplayerID;
        ObserveRegion(steering);
        SelectDepth(Pool[0].Depth);
        string result="Arrived at "+Sea.Areas[Here.Area]+".";
        if (steering && trip.TrawlDay==Game1.Date.TotalDays && Read("net"+index)!=day.ToString())
        {
            int n=0;
            while (n<(Spec=="Captain"?2:1) && Give(0)) n++;
            if (n>0) Write("net"+index,day);
            result+=n==0 ? " Backpack full. Net empty." : $" Netted {n} minnow(s).";
        }
        sailingAims.TryGetValue(trip.NavigationRequest,out var request);
        bool accepted=request!=null&&request.TripId==trip.Id&&request.Leg==trip.Leg
            &&request.Destination==destination&&trip.Navigator==Player.UniqueMultiplayerID;
        foreach(string key in sailingAims.Where(pair=>pair.Value.TripId!=trip.Id||pair.Value.Leg<=trip.Leg).Select(pair=>pair.Key).ToArray())
            sailingAims.Remove(key);
        // A selection is for exactly one accepted leg and one fisher. It is
        // never inferred from a stale open chart or a different sailor's crossing.
        if(accepted&&request is {Row:>=0}&&request.Row<Pool.Length)
        {
            var target=Pool[request.Row];
            if(target.Active&&target.Depth<=MaxDepth)
            {
                SelectDepth(target.Depth);
                trackedLane=FishingPools.Lane(request.Row);
            }
        }
        bool toDeck=accepted&&request!.FromChart&&(Game1.activeClickableMenu==this||Context.IsPlayerFree);
        Go(View.Deck,result);
        if(toDeck)
        {
            Game1.addHUDMessage(new HUDMessage(result));
            FishFromDeck();
        }
    }

    private void Buy(int part)
    {
        var gear=Sea.Parts[part];
        if (Has(part) || ModEntry.FarmRank<gear.Rank) return;
        if (Player.Money<gear.Cost) { notice="Not enough gold."; return; }
        ModEntry.Send("buy",part);
        Go(View.Yard);
    }

    private int[] Pairs => Enumerable.Range(0,15).Where(i=>Count(i)>=2).ToArray();
    private int SelectedPair => Pairs.Length==0 ? -1 : Pairs[pairIndex%Pairs.Length];

    private void Rescue()
    {
        if (Departing||!ModEntry.AtSea(Player)||!Here.Wreck || Rank<19 || Read("salvage")==day.ToString()) return;
        if (!Give(17)) { notice="Backpack full."; return; }
        Write("salvage",day);
        Write("seen17",1);
        Go(View.Deck,"Found a Wreck Medallion!");
    }

    private void Cast()
    {
        Go(View.Cast);
    }

    private int Fish(int lane) => lane switch {3=>Boss,5=>Here.Area==0?4:(Here.Area+1)*3,6=>10,_=>Pool[FishingPools.Row(lane)].Id};
    private float LaneDepth(int lane) => lane switch {3=>285,5=>Floor*.38f,6=>142,_=>Pool[FishingPools.Row(lane)].Depth};
    private (int,bool,bool,bool,bool,int) menuState;
    private (int,bool,bool,bool,bool,int) MenuState()=>(Game1.timeOfDay,Game1.isRaining,ModEntry.OnShip(Player),Has(2),Has(5),ModEntry.FarmRank);
    public override void update(GameTime time)
    {
        base.update(time);
        if ((int)Game1.stats.DaysPlayed!=day || (Game1.currentLocation.Name!="Beach" && !ModEntry.Aboard(Game1.currentLocation.Name))) { exitThisMenu(); return; }
        if((view is View.Chart or View.Deck or View.Tank)&&MenuState()!=menuState)Actions();
        if(view==View.Yard&&commands.Take(Sea.Parts.Length).Where((c,i)=>c.Enabled!=(!Has(i)&&ModEntry.FarmRank>=Sea.Parts[i].Rank&&Player.Money>=Sea.Parts[i].Cost)).Any())Actions();
        float dt=Math.Min(.05f,(float)time.ElapsedGameTime.TotalSeconds);
        clock+=dt;
        bool Held(params SButton[] keys) => keys.Any(k=>helper.Input.IsDown(k));
        if (view==View.Deck)
        {
            int dir=(Held(SButton.D)?1:0)-(Held(SButton.A)?1:0);
            deckX=Math.Clamp(deckX+dir*dt*200,385,637);
            pose=dir<0?3:dir>0?1:2;
        }
        if (view==View.Cast)
        {
            if(sonarControls!=Has(3)){Layout();Actions();}
            int dir=(Held(SButton.S,SButton.Down,SButton.DPadDown)?1:0)-(Held(SButton.W,SButton.Up,SButton.DPadUp)?1:0);
            if(dir!=0)SelectDepth(depth+dir*dt*Floor*.47f);
        }
    }
}
