using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private int Pair=>int.TryParse(Read("pair"),out int id)&&id is >=0 and <15?id:-1;
    private static int BreedingCycle(string? specialty)=>specialty=="Naturalist"?1:3;
    private int Cycle=>BreedingCycle(Spec);
    private static int AfterNight(int remaining,string? specialty)=>Math.Max(0,Math.Min(remaining,BreedingCycle(specialty))-1);
    private int NightsLeft=>int.TryParse(Read("nights"),out int n)?Math.Clamp(n,0,Cycle):
        int.TryParse(Read("spawn"),out int old)?Math.Clamp(old-day,0,Cycle):Cycle;
    private bool Attracting=>Has(2)&&Pair>=0&&Read("chum")!="off";

    // Each player owns their livewell stock. Only nights aboard count, including port.
    internal static void LivewellMorning()
    {
        var data=Game1.player.modData;
        if(!data.TryGetValue(Sea.Key+"pair",out var pair)||string.IsNullOrEmpty(pair))return;
        int today=(int)Game1.stats.DaysPlayed;
        if(data.TryGetValue(Sea.Key+"wellMorning",out var last)&&last==today.ToString())return;
        bool offshore=ModEntry.Trip.Includes(Game1.player.UniqueMultiplayerID)&&
            (ModEntry.Trip.Area>=0||!ModEntry.Trip.Embarking.Contains(Game1.player.UniqueMultiplayerID)||ModEntry.Trip.Resuming.Contains(Game1.player.UniqueMultiplayerID));
        data.TryGetValue(Sea.Key+"specialty",out var specialty);
        if(data.TryGetValue(Sea.Key+"nights",out var raw)&&int.TryParse(raw,out int remaining))
        {
            if(offshore)data[Sea.Key+"nights"]=AfterNight(remaining,specialty).ToString();
        }
        else if(data.TryGetValue(Sea.Key+"spawn",out var old)&&int.TryParse(old,out int due))
            data[Sea.Key+"nights"]=offshore?AfterNight(due-today+1,specialty).ToString():Math.Clamp(due-today,0,BreedingCycle(specialty)).ToString();
        data[Sea.Key+"wellMorning"]=today.ToString();
    }

    // In-world feeding preferences, in priority order. Only the local pool can supply a target.
    private static readonly int[] Diet={0,1,2,0,3,2,1,1,1,4,4,1,3,2,2};
    private static readonly string[] Cues={"Flashing scales","Strong scent","Hard shell","Wriggling fins","Soft glow"};
    private static readonly int[][] Preferences={
        new[]{7,5,11,10,8,708,798,267,149,705,151,14,799},
        new[]{267,149,8,11,7,798,708,5,130,10,705,14,799},
        new[]{2,149,5,14,799,708,8,798,154,267,10,705},
        new[]{267,5,151,10,798,708,7,149,8,799,14,705},
        new[]{708,149,151,11,798,5,10,7,799,8,267,14,705}
    };
    private PoolFish? TargetFor(int species,int area)
    {
        if(species<0||area<0)return null;
        int reach=Sea.Limit(Rank,Has(5));
        foreach(int id in Preferences[Diet[species]])
        {
            if(id==species)continue;
            foreach(var fish in FishingPools.Areas[area])
                if(fish.Id==id&&fish.Active&&fish.Depth<=reach)return fish;
        }
        return null;
    }
    private PoolFish? Predator()=>TargetFor(Pair,index);
    private View guideFrom;
    private int guideFish;
    private void OpenGuide()
    {
        guideFrom=view;
        guideFish=Pair>=0?Pair:Math.Max(0,SelectedPair);
        Go(View.Guide);
        selected=guideFish;
    }

    private string AttractionOdds(PoolFish target)
    {
        var rod=Player.CurrentTool as StardewValley.Tools.FishingRod??Player.Items.OfType<StardewValley.Tools.FishingRod>().FirstOrDefault();
        if(Nearest(rod?.UpgradeLevel!=1)==3&&(BaitCost==0||Count(Bait)>0))return "Giant on the line";
        double total=0,weight=0;
        foreach(var pick in Mix(rod,false))
        {
            total+=pick.Weight;
            if(Fish(pick.Lane)==target.Id)weight+=pick.Weight;
        }
        if(weight==0)return "Check your rod";
        return $"{weight/total*100:0.#}% off   /   {2*weight/(total+weight)*100:0.#}% on";
    }

    private void Tank()
    {
        if(!ModEntry.OnShip(Player)||!Has(2))return;
        int id=Pair;
        if(id<0)
        {
            id=SelectedPair;
            if(id<0){notice="Bring two matching offshore fish.";return;}
            var source=Player.Items.OfType<StardewValley.Object>().Where(p=>p.QualifiedItemId=="(O)"+Sea.Id(id))
                .OrderBy(p=>p.Quality).SelectMany(p=>Enumerable.Repeat(p,Math.Min(2,p.Stack))).Take(2).ToArray();
            if(source.Length!=2)return;
            Write("broodQuality",string.Join(",",source.Select(p=>p.Quality)));
            foreach(var fish in source)
            {
                if(fish.Stack>1)fish.Stack--;
                else Player.Items[Player.Items.IndexOf(fish)]=null;
            }
            Write("pair",id);
            Write("chum","on");
            Write("nights",Cycle);
            Go(View.Tank,"Both fish stay aboard until you take them back.");
        }
        else if(NightsLeft==0)
        {
            if(!Give(id)){notice="Make room for the young fish.";return;}
            Write("nights",Cycle);
            Go(View.Tank,"Young fish moved to backpack.");
        }
    }

    private void ReturnPair()
    {
        if(!ModEntry.OnShip(Player)||Pair<0)return;
        if(NightsLeft==0){notice="Collect the young fish first.";return;}
        var grades=Read("broodQuality").Split(',').Select(s=>int.TryParse(s,out int q)?q:0).ToArray();
        // Older saves stored only a species, so their pair has normal quality.
        if(grades.Length!=2)grades=new[]{0,0};
        var stacks=grades.GroupBy(q=>q).Select(g=>ItemRegistry.Create("(O)"+Sea.Id(Pair),g.Count(),g.Key)).ToArray();
        if(!ModEntry.CanReturnItems(Player,stacks)){notice="Make room for both fish first.";return;}
        foreach(var stack in stacks)Player.addItemToInventoryBool(stack);
        Write("pair","");Write("broodQuality","");Write("spawn","");Write("nights","");
        Go(View.Tank,"Both fish moved to backpack.");
    }
}
