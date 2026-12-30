using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private int Pair=>int.TryParse(Read("pair"),out int id)&&id is >=0 and <15?id:-1;
    private int Cycle=>Spec=="Naturalist"?1:3;
    private int NightsLeft=>int.TryParse(Read("nights"),out int n)?Math.Clamp(n,0,Cycle):
        int.TryParse(Read("spawn"),out int old)?Math.Clamp(old-day,0,Cycle):Cycle;
    private bool Attracting=>Has(2)&&Pair>=0&&Read("chum")!="off";

    // Each player owns their livewell stock. Only nights on an active voyage count.
    internal static void LivewellMorning()
    {
        var data=Game1.player.modData;
        if(!data.TryGetValue(Sea.Key+"pair",out var pair)||string.IsNullOrEmpty(pair))return;
        int today=(int)Game1.stats.DaysPlayed;
        if(data.TryGetValue(Sea.Key+"wellMorning",out var last)&&last==today.ToString())return;
        bool offshore=ModEntry.Trip.Area>=0&&ModEntry.Trip.Includes(Game1.player.UniqueMultiplayerID);
        if(data.TryGetValue(Sea.Key+"nights",out var raw)&&int.TryParse(raw,out int remaining))
        {
            if(offshore)data[Sea.Key+"nights"]=Math.Max(0,remaining-1).ToString();
        }
        else if(data.TryGetValue(Sea.Key+"spawn",out var old)&&int.TryParse(old,out int due))
            data[Sea.Key+"nights"]=Math.Clamp(due-today,0,3).ToString();
        data[Sea.Key+"wellMorning"]=today.ToString();
    }

    // Prefer a seasonal visitor when present. Never bypass habitat or line limits.
    private PoolFish? Predator()
    {
        if(Departing)return null;
        int preferred=Here.Area switch {0=>708,1=>149,2=>7,3=>10,_=>11};
        int alternate=Here.Area switch {0=>1,1=>5,2=>8,3=>798,_=>798};
        bool Eligible(PoolFish p)=>p.Id!=Pair&&p.Active&&p.Depth<=MaxDepth;
        return Pool.FirstOrDefault(p=>p.Id==preferred&&Eligible(p))??Pool.FirstOrDefault(p=>p.Id==alternate&&Eligible(p));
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
        return $"{weight/total*100:0.#}% to {2*weight/(total+weight)*100:0.#}% with lure";
    }

    private void Tank()
    {
        if(!Has(2))return;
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
        if(Pair<0)return;
        if(NightsLeft==0){notice="Collect the young fish first.";return;}
        var grades=Read("broodQuality").Split(',').Select(s=>int.TryParse(s,out int q)?q:0).ToArray();
        // Older saves stored only a species, so their pair has normal quality.
        if(grades.Length!=2)grades=new[]{0,0};
        var stacks=grades.GroupBy(q=>q).Select(g=>ItemRegistry.Create("(O)"+Sea.Id(Pair),g.Count(),g.Key)).ToArray();
        int needed=stacks.Count(stack=>!Player.Items.Any(existing=>existing!=null&&existing.canStackWith(stack)
            &&existing.maximumStackSize()-existing.Stack>=stack.Stack));
        if(Player.Items.Count(i=>i==null)<needed){notice="Make room for both fish first.";return;}
        foreach(var stack in stacks)Player.addItemToInventoryBool(stack);
        Write("pair","");Write("broodQuality","");Write("spawn","");Write("nights","");
        Go(View.Tank,"Both fish moved to backpack.");
    }
}
