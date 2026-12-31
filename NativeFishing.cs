using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;

namespace DeepWaters;

public sealed partial class ModEntry
{
    internal const string Boat = "NsTut_DeepWaters_Tidefin";
    private static readonly PerScreen<Voyage?> Active = new(()=>null);

    private void InstallFishing()
    {
        var harmony=new Harmony(ModManifest.UniqueID);
        harmony.Patch(AccessTools.Method(typeof(BobberBar),nameof(BobberBar.update)),
            transpiler:new HarmonyMethod(typeof(ModEntry),nameof(AdjustReelGain)));
        harmony.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.getFish)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(OffshoreBite)));
        harmony.Patch(AccessTools.Method(typeof(FishingRod),nameof(FishingRod.beginUsing)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(AllowCast)));
        harmony.Patch(AccessTools.Method(typeof(FishingRod),nameof(FishingRod.DoFunction)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(AllowFishingAction)));
        Helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(Context.IsWorldReady&&Game1.currentLocation?.Name==Boat&&Game1.player.CurrentTool is FishingRod
                &&e.Button.IsUseToolButton()&&!OnShip(Game1.player))
            {
                Helper.Input.Suppress(e.Button);
                Game1.showRedMessage("Board the Tidefin at the gangway before fishing.");
            }
        };
        harmony.Patch(AccessTools.Method(typeof(FishingRod),nameof(FishingRod.playerCaughtFishEndFunction)),
            postfix:new HarmonyMethod(typeof(ModEntry),nameof(RecordCatch)));
        Helper.Events.Display.RenderedActiveMenu+=(_,e)=>{
            if(Context.IsWorldReady&&Game1.currentLocation?.Name==Boat&&AtSea(Game1.player)&&Game1.activeClickableMenu is BobberBar bar)
                Active.Value?.DrawFight(e.SpriteBatch,bar);
        };
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>Active.ResetAllScreens();
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
            if (!Context.IsWorldReady || Game1.currentLocation?.Name!=Boat||!AtSea(Game1.player)) return;
            Active.Value?.UpdateDrift();
            if (Game1.activeClickableMenu is BobberBar bar) Active.Value?.Tune(bar);
        };
    }

    private static bool BlockDockedFishing(FishingRod rod,GameLocation location,Farmer? who)
    {
        if(location.Name!=Boat)return false;
        if(who==null)return Trip.Area<0;
        if(OnShip(who))return false;
        // Match vanilla FishingRod.beginUsing's exhausted early-return
        // cleanup. No animation, stamina, bait/tackle, or fishing catch.
        if(who.IsLocalPlayer)
        {
            who.CanMove=!Game1.eventUp;
            who.UsingTool=false;
            who.canReleaseTool=false;
            rod.doneFishing(null,false);
        }
        return true;
    }
    private static bool AllowCast(FishingRod __instance,GameLocation location,Farmer who,ref bool __result)
    {
        if(who==Game1.player&&location.Name==Boat&&!__instance.isFishing&&!__instance.isNibbling)
            Active.Value?.ResetDrift();
        if(!BlockDockedFishing(__instance,location,who))return true;
        __result=true;
        return false;
    }
    private static bool AllowFishingAction(FishingRod __instance,GameLocation location,Farmer? who)
        =>!BlockDockedFishing(__instance,location,who);

    private static bool OffshoreBite(GameLocation __instance, Farmer who, float millisecondsAfterNibble, string bait, int waterDepth, double baitPotency, Vector2 bobberTile, ref Item __result)
    {
        if (__instance.Name!=Boat || who!=Game1.player) return true;
        if(!OnShip(who)){__result=ItemRegistry.Create("(O)152");return false;}
        if(!AtSea(who))
        {
            // Map the docked deck bobber to the adjacent Beach waters,
            // retaining vanilla season/weather/zone/bait logic. The prefix
            // ignores the Beach invocation, so offshore pools never leak here.
            var beach=Game1.getLocationFromName("Beach");
            var tile=new Vector2(Math.Clamp(bobberTile.X+Berth.X-17,0,beach.Map.Layers[0].LayerWidth-1),
                Math.Clamp(bobberTile.Y+Berth.Y-13,0,beach.Map.Layers[0].LayerHeight-1));
            __result=beach.getFish(millisecondsAfterNibble,bait,waterDepth,who,baitPotency,tile,"Beach");
            return false;
        }
        if(millisecondsAfterNibble<0||who.CurrentTool is not FishingRod rod||!rod.isNibbling||Active.Value is not {} trip)return true;
        __result=trip.Bite(rod);
        return false;
    }

    private static void RecordCatch(FishingRod __instance)
    {
        if(Game1.player?.CurrentTool!=__instance || !__instance.fishCaught) return;
        if(Game1.currentLocation?.Name==Boat&&!OnShip(Game1.player))return;
        int index=Array.FindIndex(Rarity.All,f=>"(O)"+f.ItemId==__instance.whichFish.QualifiedItemId);
        if(index>=0) Game1.player.modData[Rarity.All[index].TodayKey]=Game1.stats.DaysPlayed.ToString();
        if (Game1.currentLocation?.Name==Boat&&AtSea(Game1.player))
            Active.Value?.Record(__instance.whichFish.QualifiedItemId);
    }
}

internal sealed partial class Voyage
{

    private BobberBar? tuned;
    private int pending=-1, last=-1, releaseXp;
    private int phase;
    internal static readonly int[] Difficulty={65,71,76,75,80,85,85,89,92,90,94,98,96,101,105,110,120};
    private static readonly string[] Motion={"smooth","mixed","sinker","dart","floater","smooth","dart","dart","mixed","floater","mixed","sinker","smooth","mixed","sinker","mixed","mixed"};
    internal static string FishData(int id) =>
        $"{Sea.Species[id].Name}/{Difficulty[id]}/{Motion[id]}/{5+id*2}/{14+id*4}/600 2600/spring summer fall winter/both/1 .1 2 .1/0/.1/.1/0";

    internal void OpenDeck()
    {
        Go(View.Deck);
        Game1.activeClickableMenu=this;
    }

    private void FishFromDeck()
    {
        if (Player.CurrentTool is not FishingRod)
        {
            int slot=Player.Items.ToList().FindIndex(i=>i is FishingRod);
            if(slot>=0)Player.CurrentToolIndex=slot;
        }
        Go(View.Deck);
        exitThisMenu();
        if (Game1.currentLocation?.Name!=ModEntry.Boat)
            Game1.warpFarmer(ModEntry.Boat,24,18,2);
    }

    private void Ashore()
    {
        if(Departing)
        {
            if(Game1.currentLocation?.Name==ModEntry.Cabin)
            {
                exitThisMenu();
                Game1.warpFarmer(ModEntry.Boat,19,18,2);
            }
            else {exitThisMenu();ModEntry.LeaveDockedShip();}
            return;
        }
        if(ModEntry.Trip.Course!=null){notice="Another crossing is pending.";return;}
        var order=ModEntry.CreateReturnOrder();
        exitThisMenu();
        var map=Game1.currentLocation;
        map.createQuestionDialogue("Return everyone to port and sell all packed fish?",map.createYesNoResponses(),
            (_,answer)=>{
                if(answer=="Yes"){ModEntry.Dispatch(order);return;}
                // Replacing the question inside answerDialogue skips Stardew's movement cleanup.
                Game1.afterDialogues+=()=>{
                    if(Game1.currentLocation==map && Game1.activeClickableMenu==null &&
                        ModEntry.Trip.Includes(Player.UniqueMultiplayerID)) OpenDeck();
                };
            });
    }

    private int Nearest(bool includeGiant)
    {
        int best=0;
        float distance=float.MaxValue;
        for(int lane=0;lane<Pool.Length+4;lane++)
        {
            if(!Visible(lane) || LaneDepth(lane)>MaxDepth || (lane==3 && (!includeGiant || Math.Abs(depth-285)>6))) continue;
            float delta=Math.Abs((lane==3?depth:WorkingDepth)-LaneDepth(lane));
            if(lane==3)return 3;
            if(delta<distance) { best=lane;distance=delta; }
        }
        return best;
    }

    private FishingRod? PreviewRod=>Player.CurrentTool as FishingRod??Player.Items.OfType<FishingRod>().FirstOrDefault();

    private static bool RodAllows(FishingRod? rod,int id)
    {
        if(rod?.UpgradeLevel!=1)return true;
        if(id<18)return Difficulty[id]<50;
        return Game1.content.Load<Dictionary<string,string>>("Data/Fish").TryGetValue(id.ToString(),out var data)
            &&int.TryParse(data.Split('/').ElementAtOrDefault(1),out int difficulty)&&difficulty<50;
    }

    // Every eligible species gets a baseline chance plus a smooth peak around its
    // preferred depth. Current widens that peak. The daily school adds a small bonus.
    private double DepthSpread=>Math.Max(1,Math.Min(Sea.Floors[Here.Area],MaxDepth)*(.23+.045*Current-(Has(6)&&Here.Area>=3?.04:0)));
    private IEnumerable<(int Lane,double Weight)> Mix(FishingRod? rod,bool? attract=null)
    {
        int nearest=Nearest(false);
        string? bait=rod?.GetBait() is {QualifiedItemId:"(O)SpecificBait"} lure?lure.preservedParentSheetIndex.Value:null;
        double spread=DepthSpread;
        int? predator=(attract??Attracting)?Predator()?.Id:null;
        for(int i=0;i<Pool.Length+4;i++)
        {
            if(i==3||!Visible(i)||LaneDepth(i)>MaxDepth)continue;
            int id=Fish(i);
            string key=id<18?Sea.Id(id):id.ToString();
            if(!RodAllows(rod,id))continue;
            double gap=(WorkingDepth-LaneDepth(i))/spread;
            double w=.10+1/(1+gap*gap);
            if(i==FishingPools.Lane(Here.School))w*=1+SchoolBonusPercent/100d;
            if(i==nearest)w*=1.28;
            if(id==predator)w*=2;
            if(bait==key)w*=6;
            yield return (i,w);
        }
    }

    // Apply drift after bait, livewell, school and depth bonuses. Only
    // eligible ordinary local fish can absorb the lost targeting share.
    private (int Lane,double Weight)[] BiteMix(FishingRod rod)
    {
        var choices=Mix(rod).ToArray();
        double share=drifting==rod && Current>0?schoolTrack.TargetShare:1;
        if(share>=1)return choices;
        bool Common(int lane)=>(lane<3||lane>=7)&&Pool[FishingPools.Row(lane)].Bycatch;
        int common=choices.Count(c=>Common(c.Lane));
        if(common==0)return choices;
        double extra=choices.Sum(c=>c.Weight)*(1-share)/common;
        for(int j=0;j<choices.Length;j++)
        {
            var (lane,weight)=choices[j];
            choices[j]=(lane,weight*share+(Common(lane)?extra:0));
        }
        return choices;
    }

    private string? vanillaHook;
    internal Item Bite(FishingRod rod)
    {
        Item Seaweed()
        {
            pending=-1;
            return ItemRegistry.Create("(O)152");
        }
        int lane=Nearest(rod.UpgradeLevel!=1);
        if (lane==3 && BaitCost>0)
        {
            if(Count(Bait)>0) Consume(Bait,1);
            else
            {
                Game1.showRedMessage($"The giant needs a {Sea.Species[Bait].Name}.");
                lane=Nearest(false);
            }
        }
        vanillaHook=null;
        if(lane!=3)
        {
            var mix=BiteMix(rod);
            if(mix.Length==0)return Seaweed();
            double roll=Game1.random.NextDouble()*mix.Sum(c=>c.Weight);
            foreach(var choice in mix)
            {
                lane=choice.Lane;
                roll-=choice.Weight;
                if(roll<=0)break;
            }
        }
        int id=Fish(lane);
        if(id>=18)
        {
            pending=-1;
            vanillaHook=id.ToString();
            return ItemRegistry.Create("(O)"+id);
        }
        pending=id;
        var fish=ItemRegistry.Create("(O)"+Sea.Id(id));
        if(id>=15) fish.SetTempData("IsBossFish",true);
        return fish;
    }

    internal void Tune(BobberBar bar)
    {
        if(bar.whichFish!=(pending<0?vanillaHook:Sea.Id(pending)))return;
        if(tuned!=bar)
        {
            tuned=bar;
            fight=new OffshoreFight(bar,pending);
            phase=0;
            if (Career=="angler") bar.distanceFromCatchPenaltyModifier*=.75f;
            int oldHeight=bar.bobberBarHeight;
            int height=ReelZone.OffshoreHeight(oldHeight+(Has(5)?12:0));
            float fraction=bar.bobberBarPos/Math.Max(1,ReelZone.Track-oldHeight);
            bar.bobberBarHeight=height;
            bar.bobberBarPos=Math.Clamp(fraction,0,1)*(ReelZone.Track-height);
        }
        fight?.Advance();
        if(pending<15) return;
        int next=bar.distanceFromCatching>=.78f?3:bar.distanceFromCatching>=.5f?2:1;
        if(next<=phase) return;
        phase=next;
        bar.motionType=phase==1 ? 0 : phase==2 ? (pending==15?4:3) : 1;
    }

    internal void Record(string qualified)
    {
        if(pending<0){last=-1;return;}
        if(qualified!="(O)"+Sea.Id(pending)) return;
        ModEntry.Learn("log");
        ModEntry.Learn("release");
        last=pending;
        pending=-1;
        tuned=null;
        bool first=Read("seen"+last)=="";
        Write("seen"+last,1);
        if(last>=15) Write("giant",day);
        int research=(last>=15?200:45+Here.Area*22)+(first?100:0);
        if(Career=="biology") research+=research/4;
        releaseXp=research/5;
        Player.gainExperience(1,research);
        Game1.addHUDMessage(new HUDMessage($"Field log: {Sea.Species[last].Name}   +{research} Fishing XP",2));
    }

    private void Release()
    {
        if(Departing||!ModEntry.AtSea(Player))return;
        if(last<0 || Count(last)<1) return;
        Consume(last,1);
        Player.gainExperience(1,releaseXp);
        last=-1;
        Go(View.Deck,$"Released one fish. +{releaseXp} Fishing XP");
    }
}
