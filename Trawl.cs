using System.Text.Json;
using StardewValley;

namespace DeepWaters;

internal sealed record TrawlHaul(string ItemId,int Count,bool School)
{
    internal Item Stack()=>ItemRegistry.Create("(O)"+ItemId,Count);

    // Use the chart's school row and the navigator's own reach. The net
    // never substitutes for special fights, submarine fish or wreck dives.
    internal static TrawlHaul? Select(Site site,int reach,string season,int time,bool rain,bool captain)
    {
        var pool=FishingPools.Areas[site.Area];
        var options=pool.Where(p=>p.Bycatch&&p.Depth<=reach&&p.Matches(season,time,rain)
            &&p.Id is not (>=12 and <=17 or 798 or 799 or 800)).ToArray();
        if(options.Length==0)return null;
        var school=pool[site.School];
        bool match=options.Contains(school);
        // Phase is a stable farm/day/region roll. Never consume game RNG.
        var fish=match?school:options[site.Phase%options.Length];
        return new(fish.ItemId,(match?2:1)*(captain?2:1),match);
    }
}

public sealed partial class ModEntry
{
    private const string PendingNet=Sea.Key+"pendingNet";

    // Called by the host only on a committed leg. Nothing here can deny
    // passage. A skipped haul leaves another crossing eligible today.
    private TrawlHaul? ReserveTrawl(Farmer sailor,Expedition trip)
    {
        trip.TrawlDay=null;
        string net="shipNet/"+trip.Area;
        int today=Game1.Date.TotalDays;
        if(Shared("part4")!="1"||Shared(net)==today.ToString())return null;
        var site=Sea.Chart((long)Game1.uniqueIDForThisGame,(int)Game1.stats.DaysPlayed)[trip.Area];
        int reach=Sea.Limit(Level(sailor),Shared("part5")=="1");
        bool captain=sailor.modData.TryGetValue(Sea.Key+"specialty",out var spec)&&spec=="Captain";
        var haul=TrawlHaul.Select(site,reach,Game1.currentSeason,Game1.timeOfDay,Game1.isRaining,captain);
        if(haul==null){Notice(sailor,"No trawl fish in reach. Try another crossing.");return null;}
        if(sailor.modData.ContainsKey(PendingNet)||!CanReturnItems(sailor,new[]{haul.Stack()}))
        {Notice(sailor,"Make room for the net and sail here again.");return null;}
        Game1.MasterPlayer.modData[Sea.Key+net]=today.ToString();
        trip.TrawlDay=today;
        return haul;
    }

    // The same once-only receipt that charges the navigator delivers the
    // whole stack. If inventory changed in transit, retain it on the owner.
    private static void ReceiveTrawl(Farmer player,TrawlHaul haul)
    {
        var stack=haul.Stack();
        if(!CanReturnItems(player,new[]{stack}))
        {
            if(!player.modData.ContainsKey(PendingNet))
            {
                player.modData[PendingNet]=JsonSerializer.Serialize(haul);
                Game1.showRedMessage("Make room in your backpack for the trawl catch.");
            }
            return;
        }
        player.addItemToInventoryBool(stack);
        player.modData.Remove(PendingNet);
        string label=haul.School?"School haul":"Trawl";
        Game1.addHUDMessage(new HUDMessage($"{label}: {haul.Count} x {stack.DisplayName}"));
    }

    private static void RetryTrawl(Farmer player)
    {
        if(player.modData.TryGetValue(PendingNet,out var raw)&&JsonSerializer.Deserialize<TrawlHaul>(raw) is {} haul)
            ReceiveTrawl(player,haul);
    }
}
