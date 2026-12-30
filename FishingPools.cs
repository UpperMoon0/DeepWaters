using StardewValley;

namespace DeepWaters;

// Species IDs below 18 belong to the offshore log. Higher IDs are vanilla objects.
internal sealed record PoolFish(int Id,int Depth,string Rule="Any time")
{
    internal string ItemId=>Id<18?Sea.Id(Id):Id.ToString();
    internal string Name=>Id<18?Sea.Species[Id].Name:ItemRegistry.GetDataOrErrorItem("(O)"+ItemId).DisplayName;
    internal bool Active=>Matches(Game1.currentSeason,Game1.timeOfDay,Game1.isRaining);
    internal bool Matches(string season,int time,bool rain)=>Rule switch
    {
        "Any time"=>true,
        "Rain"=>rain,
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
        new PoolFish[]{new(0,8),new(1,22),new(2,35,"After 6 pm"),new(129,12,"Spring or fall"),new(3,28,"Dry weather")},
        new PoolFish[]{new(3,8),new(4,22,"Before noon"),new(5,35),new(149,14,"Summer"),new(2,30,"Rain")},
        new PoolFish[]{new(6,17),new(7,44,"Dry weather"),new(8,71),new(130,32,"Summer or winter"),new(5,60,"Rain")},
        new PoolFish[]{new(9,35),new(10,88),new(11,142,"After 8 pm"),new(151,62,"Winter"),new(8,115,"Before noon")},
        new PoolFish[]{new(12,66),new(13,165,"After 6 pm"),new(14,267),new(155,110,"After 8 pm"),new(11,215,"Rain")}
    };
    internal static int Lane(int row)=>row<3?row:row+4;
    internal static int Row(int lane)=>lane>=7?lane-4:lane;
}
