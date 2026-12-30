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
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
            if (!Context.IsWorldReady || Game1.currentLocation?.Name!=Boat) return;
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
        if(Departing){OpenChart();return;}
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
        if (Game1.currentLocation?.Name!=ModEntry.Boat)
            Game1.warpFarmer(ModEntry.Boat,24,18,2);
    }

    private void Ashore()
    {
        if(!ModEntry.AtHelm){notice="Only the captain can return the crew.";return;}
        exitThisMenu();
        var map=Game1.currentLocation;
        map.createQuestionDialogue("Return everyone to port and sell all packed fish?",map.createYesNoResponses(),
            (_,answer)=>{if(answer=="Yes")ModEntry.Send("return");else OpenDeck();});
    }

    private int Nearest(bool includeGiant)
    {
        int best=0;
        float distance=float.MaxValue;
        for(int lane=0;lane<9;lane++)
        {
            if(!Visible(lane) || LaneDepth(lane)>MaxDepth || (lane==3 && (!includeGiant || Math.Abs(depth-285)>6))) continue;
            float delta=Math.Abs(depth-LaneDepth(lane));
            if(delta<distance) { best=lane;distance=delta; }
        }
        return best;
    }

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
        if(lane!=3)
        {
            // The rigged depth favors a fish. Current can carry the lure to another active school.
            var available=Enumerable.Range(0,Pool.Length).Select(FishingPools.Lane)
                .Where(i=>Visible(i)&&LaneDepth(i)<=MaxDepth).ToArray();
            if(available.Length==0)return Seaweed();
            int favored=FishingPools.Lane(Here.School);
            int school=available.Contains(favored)&&Game1.random.NextDouble()<.5?favored:available[Game1.random.Next(available.Length)];
            double drift=.20+.05*Current-(Has(6)&&Here.Area>=3?.15:0);
            if(rod.GetBait() is {QualifiedItemId:"(O)SpecificBait"} bait)
            {
                string target=bait.preservedParentSheetIndex.Value;
                string Key(int i)=>Fish(i)<18?Sea.Id(Fish(i)):Fish(i).ToString();
                if(target==Key(lane))drift=0;
                else if(available.FirstOrDefault(i=>Key(i)==target,-1) is int match&&match>=0){school=match;drift=.8;}
            }
            if(Game1.random.NextDouble()<drift)lane=school;
        }
        int id=Fish(lane);
        if(rod.UpgradeLevel==1)
        {
            int difficulty=id<18?Difficulty[id]:int.Parse(Game1.content.Load<Dictionary<string,string>>("Data/Fish")[id.ToString()].Split('/')[0]);
            if(difficulty>=50)return Seaweed();
        }
        if(id>=18)
        {
            pending=-1;
            return ItemRegistry.Create("(O)"+id);
        }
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
        if(pending<0){last=-1;return;}
        if(qualified!="(O)"+Sea.Id(pending)) return;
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
