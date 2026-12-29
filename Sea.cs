namespace DeepWaters;

internal record Catch(string Name, int Price, string Note);
internal record Gear(string Name, int Rank, int Cost, string Effect);
internal record Site(int Area, int Current, int School, bool Wreck, int Phase);

internal static class Sea
{
    internal const string Key = "NsTut.DeepWaters/";
    internal static string Id(int i) => "NsTut.DeepWaters_" + i;
    internal static readonly string[] Areas = { "Coastal Waters", "Coral Reefs", "Open Ocean", "Midnight Waters", "The Abyss" };
    internal static readonly int[] Gates = {11,13,16,18,19};
    internal static readonly int[] Floors = {40,40,80,160,300};
    internal static readonly Catch[] Species = {
        new("Spray Minnow",75,"A silver flash among the breakers."),
        new("Copper Mullet",105,"Its whiskers taste the sand."),
        new("Bell Crab",135,"Its claws chime against the rocks."),
        new("Sunstripe",120,"It shelters between fans of coral."),
        new("Rose Seahorse",155,"Pairs dance at first light."),
        new("Mosaic Ray",190,"A living patchwork on the reef floor."),
        new("Skipfin",170,"It glides just above the swells."),
        new("Lance Marlin",215,"Its bill cuts a wake like a knife."),
        new("Crown Tuna",260,"The oldest grow a golden crest."),
        new("Moon Jelly",220,"Its light pulses with the tide."),
        new("Beacon Squid",270,"A streak of fire in the dark."),
        new("Starjaw",310,"The lure mimics a drifting star."),
        new("Ghost Ribbon",275,"Nearly transparent under pressure."),
        new("Ember Nautilus",335,"Its shell holds a spiral of warm gas."),
        new("Vault Lobster",395,"Its shell is dusted with flecks of gold."),
        new("Tidekeeper",1800,"A gentle giant that follows the warm current."),
        new("Frost Maw",2000,"It sings beneath the winter storms."),
        new("Wreck Medallion",650,"A brass token from a lost expedition.")
    };
    internal static readonly Gear[] Parts = {
        new("Engine",11,1800,"Halve sailing energy"),
        new("Hull",12,2400,"Calm rough currents"),
        new("Livewell",13,3200,"Keep a breeding pair"),
        new("Sonar",14,4000,"Identify passing fish"),
        new("Trawl",16,6000,"Net a minnow per new site"),
        new("Winch",17,7500,"160 m line and faster reel"),
        new("Lights",18,8500,"Wider hook range in deep waters")
    };

    internal static Site[] Chart(long farm, int day)
    {
        var rng = new Random(unchecked((int)farm + 7919*day));
        var sites = new Site[15];
        for (int i=0; i<sites.Length; i++)
            sites[i] = new Site(i/3,rng.Next(3),rng.Next(3),false,rng.Next(360));
        int wreck = rng.Next(12,15);
        sites[wreck] = sites[wreck] with { Wreck=true };
        return sites;
    }

    internal static int Limit(int rank, bool winch) => rank switch
    {
        <12 => 15, <16 => 40, <18 => rank>=17 && winch ? 160 : 80, 18 => 160, _ => 300
    };
    internal static int Depth(int area, int band) => Floors[area] * new[]{22,55,89}[band] / 100;
}

internal sealed class Fight
{
    internal float Tension = 32, Progress = 12, Time;
    internal bool Surge => Time % 3.8f > 2.45f;
    internal int Step(float dt, bool pull, int strength, bool angler, bool winch)
    {
        Time += dt;
        float strain = (Surge ? 65 : 19) + strength*3;
        Tension += dt * (pull ? strain * (angler ? .75f : 1) : -41);
        Tension = Math.Max(0,Tension);
        Progress += dt * (pull ? (winch ? 29 : 22)/(1+strength*.16f) : Surge ? -7 : -3);
        if (Tension>=100 || Progress<=0 || Time>=55) return -1;
        return Progress>=100 ? 1 : 0;
    }
}
