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
        harmony.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.getFish)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(OffshoreBite)));
        harmony.Patch(AccessTools.Method(typeof(FishingRod),nameof(FishingRod.playerCaughtFishEndFunction)),
            postfix:new HarmonyMethod(typeof(ModEntry),nameof(RecordCatch)));
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>Active.ResetAllScreens();
        Helper.Events.GameLoop.DayStarted+=(_,_)=>Active.Value=null;
        Helper.Events.Player.Warped+=(_,e)=>{
            if (e.IsLocalPlayer && e.OldLocation.Name==Boat && e.NewLocation.Name!=Boat) Active.Value=null;
        };
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
            if (!Context.IsWorldReady || Game1.currentLocation.Name!=Boat) return;
            if (Game1.activeClickableMenu is BobberBar bar) Active.Value?.Tune(bar);
        };
    }

    private static bool OffshoreBite(GameLocation __instance, Farmer who, float millisecondsAfterNibble, ref Item __result)
    {
        if (__instance.Name!=Boat || who!=Game1.player || millisecondsAfterNibble<0 ||
            who.CurrentTool is not FishingRod rod || !rod.isNibbling || Active.Value is not { } trip) return true;
        __result=trip.Bite(rod);
        return false;
    }

    private static void RecordCatch(FishingRod __instance)
    {
        if(Game1.player?.CurrentTool!=__instance || !__instance.fishCaught) return;
        int index=Array.FindIndex(Rarity.All,f=>"(O)"+f.ItemId==__instance.whichFish.QualifiedItemId);
        if(index>=0) Game1.player.modData[Rarity.All[index].TodayKey]=Game1.stats.DaysPlayed.ToString();
        if (Game1.currentLocation?.Name==Boat)
            Active.Value?.Record(__instance.whichFish.QualifiedItemId);
    }
}

internal sealed partial class Voyage
{
    private readonly Point beach = Game1.player.TilePoint;
    private BobberBar? tuned;
    private int pending=-1, last=-1, releaseXp;
    private int phase;
    internal static readonly int[] Difficulty={32,42,48,52,54,60,63,72,75,70,78,84,80,85,90,105,110};
    private static readonly string[] Motion={"smooth","mixed","sinker","dart","floater","smooth","dart","dart","mixed","floater","mixed","sinker","smooth","mixed","sinker","mixed","mixed"};
    internal static string FishData(int id) =>
        $"{Sea.Species[id].Name}/{Difficulty[id]}/{Motion[id]}/{5+id*2}/{14+id*4}/600 2600/spring summer fall winter/both/1 .1 2 .1/0/.1/.1/0";

    internal string Status => $"{Sea.Areas[Here.Area]}   {(int)depth} m   |   Cast your rod";
    internal void OpenDeck()
    {
        Go(View.Deck);
        Game1.activeClickableMenu=this;
    }

    private void FishFromDeck()
    {
        if (Player.CurrentTool is FishingRod training && training.UpgradeLevel==1 && Nearest(true)==3)
        {
            notice="Equip a stronger rod for a leviathan.";
            return;
        }
        if (Player.CurrentTool is not FishingRod)
        {
            int slot=Player.Items.ToList().FindIndex(i=>i is FishingRod);
            if(slot<0) { notice="Bring a rod to fish.";return; }
            Player.CurrentToolIndex=slot;
        }
        Go(View.Deck);
        exitThisMenu();
        if (Game1.currentLocation.Name!=ModEntry.Boat)
            Game1.warpFarmer(ModEntry.Boat,24,18,2);
    }

    private void Ashore()
    {
        exitThisMenu();
        if(Game1.currentLocation.Name==ModEntry.Boat)
            Game1.warpFarmer("Beach",beach.X,beach.Y,2);
    }

    private int Nearest(bool includeGiant)
    {
        int best=0;
        float distance=float.MaxValue;
        for(int lane=0;lane<7;lane++)
        {
            if(!Visible(lane) || LaneDepth(lane)>MaxDepth || (lane==3 && (!includeGiant || Math.Abs(depth-285)>6))) continue;
            float delta=Math.Abs(depth-LaneDepth(lane));
            if(delta<distance) { best=lane;distance=delta; }
        }
        return best;
    }

    internal Item Bite(FishingRod rod)
    {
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
        int school=Here.School;
        if(lane!=3 && LaneDepth(school)<=MaxDepth && school!=lane)
        {
            double drift=.20+.05*Current-(Has(6)&&Here.Area>=3?.15:0);
            var bait=rod.GetBait();
            if(bait?.QualifiedItemId=="(O)SpecificBait")
            {
                string target=bait.preservedParentSheetIndex.Value;
                if(target==Sea.Id(Fish(lane))) drift=0;
                else if(target==Sea.Id(Fish(school))) drift=.8;
            }
            if(Game1.random.NextDouble()<drift) lane=school;
        }
        int id=Fish(lane);
        if (rod.UpgradeLevel==1 && Difficulty[id]>=50) id=0;
        pending=id;
        var fish=ItemRegistry.Create("(O)"+Sea.Id(id));
        if(id>=15) fish.SetTempData("IsBossFish",true);
        return fish;
    }

    internal void Tune(BobberBar bar)
    {
        if(pending<0 || bar.whichFish!=Sea.Id(pending)) return;
        if(tuned!=bar)
        {
            tuned=bar;
            phase=0;
            if (Career=="angler") bar.distanceFromCatchPenaltyModifier*=.75f;
            if (Has(5))
            {
                bar.bobberBarHeight+=12;
                bar.bobberBarPos=Math.Min(bar.bobberBarPos,568-bar.bobberBarHeight);
            }
        }
        if(pending<15) return;
        int next=bar.distanceFromCatching>=.78f?3:bar.distanceFromCatching>=.5f?2:1;
        if(next<=phase) return;
        phase=next;
        bar.motionType=phase==1 ? 0 : phase==2 ? (pending==15?4:3) : 1;
    }

    internal void Record(string qualified)
    {
        if(pending<0 || qualified!="(O)"+Sea.Id(pending)) return;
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
        if(last<0 || Count(last)<1) return;
        Consume(last,1);
        Player.gainExperience(1,releaseXp);
        last=-1;
        Go(View.Deck,$"Released one fish. +{releaseXp} Fishing XP");
    }
}
