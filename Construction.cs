using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private const string BuildKey=Sea.Key+"shipyard/";
    private sealed record Part(string Id,string Label,int Count);
    private sealed record Step(string Name,params Part[] Parts);
    private static readonly Step[] Steps={
        new("Hull",new Part("(O)388","Wood",200),new Part("(O)709","Hardwood",50),new Part("(O)335","Iron Bars",10)),
        new("Cabin",new Part("(O)388","Wood",100),new Part("(O)338","Refined Quartz",10),new Part("(O)336","Gold Bars",5)),
        new("Engine",new Part("(O)787","Battery Packs",5),new Part("(O)335","Iron Bars",10),new Part("(O)337","Iridium Bar",1)),
        new("Final assembly",new Part("g","g",25000))
    };
    private static int ReadBuild(string key)=>Game1.MasterPlayer.modData.TryGetValue(BuildKey+key,out var raw)
        && int.TryParse(raw,out int n)?n:0;
    private const string BuildUnlockKey=BuildKey+"unlocked",FarmRankKey=BuildKey+"farmRank";
    // A ship belongs to the farm, so routes and fittings use durable farm
    // progression. Personal fishing depth, professions and encounters still
    // use the fisher's own level. Existing completed ships can sail the coast.
    internal static int FarmRank=>Math.Max(Built?11:0,Math.Clamp(ReadBuild("farmRank"),0,20));
    internal static bool RouteUnlocked(int area)=>area>=0&&area<Sea.Gates.Length&&FarmRank>=Sea.Gates[area];
    private static bool ConstructionUnlocked=>Built||Game1.MasterPlayer.modData.ContainsKey(BuildUnlockKey)
        ||Stage>0||Pending||Steps[0].Parts.Any(p=>ReadBuild(p.Id)>0);
    // Only the host records the farm-wide unlock. Never revoke it when the
    // qualifying farmer disconnects or an old save already has progress.
    private static void RefreshConstructionUnlock()
    {
        if(!StardewModdingAPI.Context.IsMainPlayer)return;
        var data=Game1.MasterPlayer.modData;
        int highest=Math.Max(FarmRank,Game1.getAllFarmers().Select(Level).DefaultIfEmpty(0).Max());
        // Existing saves already sailing or with installed gear must not lose
        // those shared unlocks on migration if the original fisher is gone.
        if(Built)
        {
            if(Trip.Area>=0&&Trip.Area<Sea.Gates.Length)highest=Math.Max(highest,Sea.Gates[Trip.Area]);
            for(int i=0;i<Sea.Parts.Length;i++)
                if(Shared("part"+i)=="1")highest=Math.Max(highest,Sea.Parts[i].Rank);
        }
        if(highest>ReadBuild("farmRank"))data[FarmRankKey]=highest.ToString();
        if(!data.ContainsKey(BuildUnlockKey)&&(ConstructionUnlocked||highest>=10))
            data[BuildUnlockKey]="1";
    }
    private static bool CanDeliver(Farmer who,Order cmd)
        =>ConstructionUnlocked&&!Built&&!Pending&&Stage==cmd.Arg&&cmd.Day==Game1.Date.TotalDays
            &&AtPier(who);
    private static int Stage=>Math.Clamp(ReadBuild("stage"),0,Steps.Length-1);
    private static bool Pending=>ReadBuild("due")>0;
    private static int Held(Part p)=>p.Id=="g"?Game1.player.Money:Game1.player.Items.CountId(p.Id);
    private static int Remaining(Part p)=>Math.Clamp(p.Count-ReadBuild(p.Id),0,p.Count);

    private void OfferDelivery()=>Game1.activeClickableMenu=new BuildMenu(this);

    private static bool TryDonationCounts(string amounts,int size,out int[] counts)
    {
        counts=amounts.StartsWith("v2:",StringComparison.Ordinal)
            ? amounts[3..].Split(',').Select(s=>int.TryParse(s,out int n)&&n>=0?n:-1).ToArray()
            : Array.Empty<int>();
        return counts.Length==size&&counts.All(n=>n>=0);
    }
    private bool DeliverParts(Farmer who,string amounts,Dictionary<string,int>? paid=null)
    {
        var parts=Steps[Stage].Parts;
        // Fixed stage-order vector, including completed slots: a concurrent
        // donation can never shift quantities onto a different material.
        if(!TryDonationCounts(amounts,parts.Length,out var counts))return false;
        if(!counts.Any(n=>n>0))return false;
        if(paid!=null&&(paid.Count!=parts.Where((p,i)=>p.Id!="g"&&counts[i]>0).Count()
            ||paid.Any(pair=>pair.Value<=0)))return false;
        for(int i=0;i<parts.Length;i++)
        {
            var p=parts[i];
            if(counts[i]<0||counts[i]>Remaining(p)||counts[i]>(p.Id=="g"?who.Money:paid?.GetValueOrDefault(p.Id)??who.Items.CountId(p.Id)))return false;
            if(paid!=null&&p.Id!="g"&&paid.GetValueOrDefault(p.Id)!=counts[i])return false;
        }
        var data=Game1.MasterPlayer.modData;
        for(int i=0;i<parts.Length;i++)
        {
            var p=parts[i];int give=counts[i];
            if(give<=0)continue;
            if(p.Id=="g")who._money-=give;
            else if(paid==null)who.Items.ReduceId(p.Id,give);
            data[BuildKey+p.Id]=(ReadBuild(p.Id)+give).ToString();
        }
        if(who==Game1.player&&counts.Any(n=>n>0))Learn("build");
        bool full=Steps[Stage].Parts.All(p=>Remaining(p)==0);
        if(full)data[BuildKey+"due"]=(Game1.Date.TotalDays+1).ToString();
        Notice(who,full?$"{Steps[Stage].Name} ready tomorrow.":"Delivery recorded.");
        return true;
    }
    private static void AdvanceBuild(int today)
    {
        if(!StardewModdingAPI.Context.IsMainPlayer||Built || !Pending || today<ReadBuild("due")) return;
        var data=Game1.MasterPlayer.modData;
        int stage=Stage;
        foreach(var p in Steps[stage].Parts) data.Remove(BuildKey+p.Id);
        data.Remove(BuildKey+"due");
        if(stage+1==Steps.Length) data[BuiltKey]="1";
        else data[BuildKey+"stage"]=(stage+1).ToString();
    }
}
