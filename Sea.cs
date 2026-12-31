namespace DeepWaters;

internal record Catch(string Name, int Price, string Note);
internal record Supply(string Id,int Count)
{
    internal string Key=>"(O)"+Id;
    internal string Name=>StardewValley.ItemRegistry.GetDataOrErrorItem(Key).DisplayName;
}
internal record Gear(string Name,int Rank,int Cost,string Effect,int Nights,params Supply[] Materials);
internal record Site(int Area, int Current, int School, bool Wreck, int Phase);

internal static class Sea
{
    internal const string Key = "NsTut.DeepWaters/";
    internal static string Id(int i) => "NsTut.DeepWaters_" + i;
    internal static readonly string[] Areas = { "Coastal Waters", "Coral Reefs", "Open Ocean", "Midnight Waters", "The Abyss" };
    internal static readonly int[] Gates = {11,13,16,18,19};
    internal static readonly int[] Floors = {40,40,80,160,300};
    internal static readonly Catch[] Species = {
        new("Spray Minnow",100,"A silver flash among the breakers."),
        new("Copper Mullet",140,"Its whiskers taste the sand."),
        new("Bell Crab",180,"Its claws chime against the rocks."),
        new("Sunstripe",160,"It shelters between fans of coral."),
        new("Rose Seahorse",200,"Pairs dance at first light."),
        new("Mosaic Ray",240,"A living patchwork on the reef floor."),
        new("Skipfin",240,"It glides just above the swells."),
        new("Lance Marlin",300,"Its bill cuts a wake like a knife."),
        new("Crown Tuna",360,"The oldest grow a golden crest."),
        new("Moon Jelly",320,"Its light pulses with the tide."),
        new("Beacon Squid",380,"A streak of fire in the dark."),
        new("Starjaw",440,"The lure mimics a drifting star."),
        new("Ghost Ribbon",400,"Nearly transparent under pressure."),
        new("Ember Nautilus",480,"Its shell holds a spiral of warm gas."),
        new("Vault Lobster",560,"Its shell is dusted with flecks of gold."),
        new("Tidekeeper",1800,"A gentle giant that follows the warm current."),
        new("Frost Maw",2000,"It sings beneath the winter storms."),
        new("Wreck Medallion",650,"A brass token from a lost expedition.")
    };
    internal static readonly Gear[] Parts = {
        new("Bronze propeller",11,15_000,"Half sailing cost",1,new Supply("336",10),new Supply("709",40)),
        new("Keel plates",12,25_000,"Reduce current by 1",2,new Supply("337",5),new Supply("335",15),new Supply("709",50)),
        new("Livewell",13,40_000,"Attract predators",2,new Supply("338",10),new Supply("787",5),new Supply("848",20)),
        new("Sonar",14,65_000,"Target fish, see odds",3,new Supply("848",30),new Supply("852",2),new Supply("74",1)),
        new("Trawl",16,15_000,"Local haul, school pairs",3,new Supply("428",10),new Supply("852",3),new Supply("910",1)),
        new("Winch",17,140_000,"160 m line, wider bar",4,new Supply("848",60),new Supply("852",5),new Supply("910",3)),
        new("Lights",18,200_000,"Focus deep bites",5,new Supply("910",5),new Supply("74",2),new Supply("896",1))
    };

    // Regions are ordered from coastal to deep. Chart artwork and the
    // positions of the flags are cosmetic, not the cost of a voyage.
    internal const int LaunchEnergy=40;
    internal static string Tired(int cost,bool offshore)=>offshore
        ?$"Need more than {cost} energy. Sleep in the cabin or return for free."
        :$"Need more than {cost} energy to depart.";
    internal static int NightDiscount(int nights)=>Math.Clamp(nights,0,3)*10;
    internal static int PassageCost(int from,int to,bool propeller,int nights)
    {
        if(to<0||from==to)return 0;
        bool launch=from<0;
        int tiers=to-Math.Max(0,from);
        int sailing=20+(tiers>=0?40*tiers:10*Math.Abs(tiers));
        int discount=launch?0:NightDiscount(nights);
        // One rounding step. The propeller discounts sailing, never the launch.
        int travel=(int)Math.Ceiling(sailing*(100-discount)/(propeller?200d:100d));
        return (launch?LaunchEnergy:0)+travel;
    }

    internal static Site[] Chart(long farm, int day)
    {
        var rng = new Random(unchecked((int)farm + 7919*day));
        var sites = new Site[Areas.Length];
        for (int i=0; i<sites.Length; i++)
            sites[i] = new Site(i,rng.Next(3),rng.Next(FishingPools.Areas[i].Length),i==4,rng.Next(360));
        return sites;
    }

    internal static int Limit(int rank, bool winch) => rank switch
    {
        <12 => 15, <16 => 40, <18 => rank>=17 && winch ? 160 : 80, 18 => 160, _ => 300
    };
    internal static int Depth(int area, int band) => FishingPools.Areas[area][band].Depth;
}
