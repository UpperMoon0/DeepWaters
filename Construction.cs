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
    private static int Stage=>Math.Clamp(ReadBuild("stage"),0,Steps.Length-1);
    private static bool Pending=>ReadBuild("due")>0;
    private static int Held(Part p)=>p.Id=="g"?Game1.player.Money:Game1.player.Items.CountId(p.Id);
    private static int Remaining(Part p)=>Math.Clamp(p.Count-ReadBuild(p.Id),0,p.Count);

    private void OfferDelivery()
    {
        int stage=Stage;
        var step=Steps[stage];
        if(Pending) { Game1.drawObjectDialogue($"{step.Name} will be ready tomorrow.");return; }
        var offers=step.Parts.Where(p=>Remaining(p)>0)
            .Select(p=>(Part:p,Give:Math.Min(Remaining(p),Held(p)))).ToArray();
        string list=string.Join(", ",offers.Select(o=>$"{o.Give}/{Remaining(o.Part)} {o.Part.Label} ({Held(o.Part)} held)"));
        string info=$"Tidefin {stage+1}/4 - {step.Name}#Delivery / still needed: {list}.";
        if(offers.All(o=>o.Give==0)) { Game1.drawObjectDialogue(info);return; }
        var map=Game1.currentLocation;
        map.createQuestionDialogue(info+"#Donate these amounts? Ready the morning after full payment.",
            map.createYesNoResponses(),(who,choice)=>{
                if(choice!="Yes" || who!=Game1.player || Built || Stage!=stage || Pending || !IsPier()
                    || !Near(Gangway) || api.GetLevel("Fishing")<10 || !ClearBerth(map)) return;
                if(offers.Any(o=>o.Give>Held(o.Part) || o.Give>Remaining(o.Part))) return;
                Send("donate",stage,string.Join(",",offers.Select(o=>o.Give)));
            });
    }

    private bool DeliverParts(Farmer who,string amounts,Dictionary<string,int>? paid=null)
    {
        var parts=Steps[Stage].Parts.Where(p=>Remaining(p)>0).ToArray();
        var counts=amounts.Split(',').Select(s=>int.TryParse(s,out int n)?n:-1).ToArray();
        if(parts.Length!=counts.Length)return false;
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
