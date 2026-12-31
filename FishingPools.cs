using StardewValley;

namespace DeepWaters;

// Species IDs below 18 belong to the offshore log. Higher IDs are vanilla objects.
internal sealed record PoolFish(int Id,int Depth,string Rule="Any time",bool Bycatch=false)
{
    internal string ItemId=>Id<18?Sea.Id(Id):Id.ToString();
    internal string Name=>Id<18?Sea.Species[Id].Name:ItemRegistry.GetDataOrErrorItem("(O)"+ItemId).DisplayName;
    internal bool Active=>Matches(Game1.currentSeason,Game1.timeOfDay,Game1.isRaining);
    internal bool Matches(string season,int time,bool rain)=>Rule switch
    {
        "Any time"=>true,
        "Rain"=>rain,
        "Before 2 pm"=>time<1400,
        "After 4 pm"=>time>=1600,
        "Dry weather"=>!rain,
        "Spring or fall"=>season is "spring" or "fall",
        "Summer or winter"=>season is "summer" or "winter",
        "Summer"=>season=="summer",
        "Winter"=>season=="winter",
        "Before noon"=>time<1200,
        "After 6 pm"=>time>=1800,
        "After 8 pm"=>time>=2000,
        _=>false
    };
}

internal static class FishingPools
{
    internal static readonly PoolFish[][] Areas={
        // Coastal Waters: baitfish, flounder and visitors from the reef.
        new PoolFish[]{
            new(0,8,Bycatch:true),new(1,22),new(2,35,"After 6 pm"),new(129,12,"Spring or fall",Bycatch:true),new(3,28,"Dry weather"),
            new(147,5,Bycatch:true),new(131,14,Bycatch:true),new(267,24,"Before 2 pm"),new(708,33),new(150,18,"Rain")
        },
        // Coral Reefs: inshore species and warm-water predators.
        new PoolFish[]{
            new(3,8,Bycatch:true),new(4,22,"Before noon"),new(5,35),new(149,14,"Summer"),new(2,30,"Rain"),
            new(1,11,Bycatch:true),new(701,17,Bycatch:true),new(154,37),new(128,19,"Summer"),new(150,26,"Rain")
        },
        // Open Ocean: pelagic schools, with larger visitors near dusk.
        new PoolFish[]{
            new(6,17,Bycatch:true),new(7,44,"Dry weather"),new(8,71),new(130,32,"Summer or winter"),new(5,60,"Rain"),
            new(705,38,Bycatch:true),new(131,9,Bycatch:true),new(151,54,"After 4 pm"),new(708,75),new(1,24,"Before noon",Bycatch:true)
        },
        // Midnight Waters: luminous species and submarine visitors.
        new PoolFish[]{
            new(9,35,Bycatch:true),new(10,88),new(11,142,"After 8 pm"),new(151,62,"Winter",Bycatch:true),new(8,115,"Before noon"),
            new(798,101,Bycatch:true),new(799,127),new(705,48,Bycatch:true),new(155,150,"After 6 pm"),new(7,73,"Dry weather")
        },
        // The Abyss: deep-water squid, benthic species and wandering lights.
        new PoolFish[]{
            new(12,66,Bycatch:true),new(13,165,"After 6 pm"),new(14,267),new(155,110,"After 8 pm"),new(11,215,"Rain"),
            new(800,250),new(799,184),new(798,145,Bycatch:true),new(10,94,Bycatch:true),new(9,44,"Before noon",Bycatch:true)
        }
    };
    internal static int Lane(int row)=>row<3?row:row+4;
    internal static int Row(int lane)=>lane>=7?lane-4:lane;
}
