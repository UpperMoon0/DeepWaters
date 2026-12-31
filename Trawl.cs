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
    // Append the net to the same host-owned cargo ledger as an ordinary
    // shipment, within the accepted leg. Backpack capacity is irrelevant;
    // the catch can be withdrawn later through the ordinary bin transaction.
    private void ReserveTrawl(Farmer sailor,Expedition trip)
    {
        trip.TrawlDay=null;
        string net="shipNet/"+trip.Area;
        int today=Game1.Date.TotalDays;
        if(Shared("part4")!="1"||Shared(net)==today.ToString())return;
        var site=Sea.Chart((long)Game1.uniqueIDForThisGame,(int)Game1.stats.DaysPlayed)[trip.Area];
        int reach=Sea.Limit(Level(sailor),Shared("part5")=="1");
        bool captain=sailor.modData.TryGetValue(Sea.Key+"specialty",out var spec)&&spec=="Captain";
        var haul=TrawlHaul.Select(site,reach,Game1.currentSeason,Game1.timeOfDay,Game1.isRaining,captain);
        if(haul==null){Notice(sailor,"No trawl fish in reach. Try another crossing.");return;}
        if(haul.Stack() is not StardewValley.Object fish||!Ledger.Sellable(fish))return;
        long owner=sailor.UniqueMultiplayerID;
        int price=PortPrice(fish,owner);
        if(price<=0)return;
        AddCargo(trip,new Lot(owner,fish.QualifiedItemId,fish.Quality,haul.Count,price));
        // Do not touch LastPacked: a passive haul is not a manual deposit.
        Game1.MasterPlayer.modData[Sea.Key+net]=today.ToString();
        trip.TrawlDay=today;
        string label=haul.School?"School haul":"Trawl";
        Notice(sailor,$"{label}: {haul.Count} x {fish.DisplayName} sent to ship bin.");
    }
}
