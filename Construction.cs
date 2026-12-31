using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private const string BuildKey=Sea.Key+"shipyard/";
    private sealed record Part(string Id,string Label,int Count);
    private sealed record Step(string Name,int Nights,params Part[] Parts);
    private static readonly Step[] Blueprint={
        new("Hull",3,new Part("(O)388","Wood",400),new Part("(O)709","Hardwood",150),new Part("(O)335","Iron Bars",15)),
        new("Cabin",3,new Part("(O)388","Wood",250),new Part("(O)709","Hardwood",50),new Part("(O)338","Refined Quartz",15),new Part("(O)336","Gold Bars",10)),
        new("Engine",2,new Part("(O)787","Battery Packs",5),new Part("(O)335","Iron Bars",15),new Part("(O)337","Iridium Bars",5)),
        new("Final assembly",2,new Part("g","g",100000))
    };
    private static readonly Step[] OriginalPlan={
        new("Hull",1,new Part("(O)388","Wood",200),new Part("(O)709","Hardwood",50),new Part("(O)335","Iron Bars",10)),
        new("Cabin",1,new Part("(O)388","Wood",100),new Part("(O)338","Refined Quartz",10),new Part("(O)336","Gold Bars",5)),
        new("Engine",1,new Part("(O)787","Battery Packs",5),new Part("(O)335","Iron Bars",10),new Part("(O)337","Iridium Bar",1)),
        new("Final assembly",1,new Part("g","g",25000))
    };
    // An invitation is not a contract. Old farms with a single contribution,
    // scheduled work or a completed stage keep the entire original contract.
    private static bool OldContract=>ReadBuild("plan")==0&&
        (Stage>0||Pending||OriginalPlan[0].Parts.Any(p=>ReadBuild(p.Id)>0));
    private static Step[] Steps=>OldContract?OriginalPlan:Blueprint;
    private static bool Started=>OldContract||ReadBuild("plan")>0;
    private static int ReadBuild(string key)=>Game1.MasterPlayer.modData.TryGetValue(BuildKey+key,out var raw)
        && int.TryParse(raw,out int n)?n:0;
    private const string BuildUnlockKey=BuildKey+"unlocked",FarmRankKey=BuildKey+"farmRank";
    // A ship belongs to the farm, so routes and fittings use durable farm
    // progression. Personal fishing depth, professions and encounters still
    // use the fisher's own level. Existing completed ships can sail the coast.
    internal static int FarmRank=>Math.Max(Built?11:0,Math.Clamp(ReadBuild("farmRank"),0,20));
    internal static bool RouteUnlocked(int area)=>area>=0&&area<Sea.Gates.Length&&FarmRank>=Sea.Gates[area];
    private static bool ConstructionUnlocked=>Built||Game1.MasterPlayer.modData.ContainsKey(BuildUnlockKey)
        ||Started;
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
    private static int Stage=>Math.Clamp(ReadBuild("stage"),0,Blueprint.Length-1);
    private static bool Pending=>ReadBuild("due")>0;
    private static int Held(Part p)=>p.Id=="g"?Game1.player.Money:Game1.player.Items.CountId(p.Id);
    private static string PartKey(int stage,Part p)=>OldContract?p.Id:$"parts/{stage}/{p.Id}";
    private static int Remaining(int stage,Part p)=>Math.Clamp(p.Count-ReadBuild(PartKey(stage,p)),0,p.Count);
    private static bool Funded(int stage)=>Steps[stage].Parts.All(p=>Remaining(stage,p)==0);

    // Physical progress and the next delivery can differ. Use the stage
    // number on the wire, never infer what an old offer was intended for.
    private static int DeliveryStage
    {
        get
        {
            if(!Pending||OldContract)return Stage;
            int next=Stage+1;
            while(next<Blueprint.Length&&Funded(next))next++;
            return Math.Min(next,Blueprint.Length-1);
        }
    }
    private static bool CanFund(int stage)=>!Built&&ConstructionUnlocked&&stage==DeliveryStage&&
        !(Pending&&OldContract)&&!Funded(stage);
    private static bool CanDeliver(Farmer who,Order cmd)=>CanFund(cmd.Arg)&&cmd.Day==Game1.Date.TotalDays&&AtPier(who);
    private static int LaunchDay()
    {
        if(!Pending||(!OldContract&&!Funded(Blueprint.Length-1))||OldContract&&Stage!=OriginalPlan.Length-1)return -1;
        int day=ReadBuild("due");
        for(int i=Stage+1;i<Steps.Length;i++)day+=Steps[i].Nights;
        return day;
    }
    private static string BuildDate(int day)
    {
        var date=new WorldDate(Game1.Date){TotalDays=day};
        return date.Localize();
    }
    private static string BuildStatus()
    {
        int launch=LaunchDay();
        if(launch>=0)return $"Launch: {BuildDate(launch)}";
        return Pending?$"{Steps[Stage].Name} ready: {BuildDate(ReadBuild("due"))}":"Bring supplies to the pier";
    }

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
        int stage=DeliveryStage;
        if(!CanFund(stage))return false;
        var plan=Steps[stage];
        var parts=plan.Parts;
        // Fixed stage-order vector, including completed slots: a concurrent
        // donation can never shift quantities onto a different material.
        if(!TryDonationCounts(amounts,parts.Length,out var counts))return false;
        if(!counts.Any(n=>n>0))return false;
        if(paid!=null&&(paid.Count!=parts.Where((p,i)=>p.Id!="g"&&counts[i]>0).Count()
            ||paid.Any(pair=>pair.Value<=0)))return false;
        for(int i=0;i<parts.Length;i++)
        {
            var p=parts[i];
            if(counts[i]<0||counts[i]>Remaining(stage,p)||counts[i]>(p.Id=="g"?who.Money:paid?.GetValueOrDefault(p.Id)??who.Items.CountId(p.Id)))return false;
            if(paid!=null&&p.Id!="g"&&paid.GetValueOrDefault(p.Id)!=counts[i])return false;
        }
        var data=Game1.MasterPlayer.modData;
        if(!Started)data[BuildKey+"plan"]="2";
        for(int i=0;i<parts.Length;i++)
        {
            var p=parts[i];int give=counts[i];
            if(give<=0)continue;
            if(p.Id=="g")who._money-=give;
            else if(paid==null)who.Items.ReduceId(p.Id,give);
            string key=PartKey(stage,p);
            data[BuildKey+key]=(ReadBuild(key)+give).ToString();
        }
        if(who==Game1.player&&counts.Any(n=>n>0))Learn("build");
        bool full=Funded(stage);
        if(full&&stage==Stage&&!Pending)data[BuildKey+"due"]=(Game1.Date.TotalDays+plan.Nights).ToString();
        Notice(who,!full?"Delivery recorded.":stage==Stage||LaunchDay()>=0?BuildStatus():$"{plan.Name} funded. Work will start automatically.");
        return true;
    }
    private static void AdvanceBuild(int today)
    {
        if(!StardewModdingAPI.Context.IsMainPlayer||Built)return;
        var data=Game1.MasterPlayer.modData;
        while(Pending&&today>=ReadBuild("due"))
        {
            int stage=Stage,due=ReadBuild("due");
            var plans=Steps;
            var keys=plans[stage].Parts.Select(p=>BuildKey+PartKey(stage,p)).ToArray();
            if(stage+1==plans.Length)
            {
                data[BuiltKey]="1";
                data[BuildKey+"launched"]=due.ToString();
            }
            else data[BuildKey+"stage"]=(stage+1).ToString();
            foreach(string key in keys)data.Remove(key);
            data.Remove(BuildKey+"due");
            if(Built||plans==OriginalPlan||!Funded(stage+1))break;
            // Anchor to the original due date, including when a save is
            // loaded after several mornings. Never charge stock twice.
            data[BuildKey+"due"]=(due+plans[stage+1].Nights).ToString();
        }
    }
}
