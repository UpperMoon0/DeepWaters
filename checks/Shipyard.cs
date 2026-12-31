using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private static void SupplyStage(int stage)
    {
        foreach(var part in Steps[stage].Parts)
            if(part.Id!="g"&&Remaining(stage,part)>0)
                Game1.player.addItemToInventoryBool(ItemRegistry.Create(part.Id,Remaining(stage,part)));
    }

    // Sandbox only. Exercise a pre-update save with just one deposited plank,
    // including migration on a pending night, then restore the idle yard.
    private void CheckOldPlan()
    {
        var data=Game1.MasterPlayer.modData;
        if(Started||Built||OldContract)throw new Exception("Unlock alone started a contract");
        int cash=Game1.player.Money;
        data[BuildKey+"(O)388"]="1";
        if(!OldContract||Remaining(0,Steps[0].Parts[0])!=199)throw new Exception("Partial legacy hull");
        Game1.player.Money=25000;
        for(int i=0;i<4;i++)
        {
            if(DeliveryStage!=i||Steps!=OriginalPlan||Pending)throw new Exception("Legacy plan lost");
            SupplyStage(i);
            var vector=Steps[i].Parts.Select(p=>Remaining(i,p));
            if(!DeliverParts(Game1.player,"v2:"+string.Join(",",vector)))throw new Exception("Legacy payment");
            RefreshConstructionUnlock();
            if(!OldContract||CanFund(i)||ReadBuild("due")!=Game1.Date.TotalDays+1)
                throw new Exception("Legacy terms or prepayment");
            AdvanceBuild(Game1.Date.TotalDays+1);
        }
        if(!Built||Game1.player.Money!=0)throw new Exception("Legacy total");
        data.Remove(BuiltKey);
        foreach(string key in new[]{"stage","launched","due"})data.Remove(BuildKey+key);
        Game1.player.Money=cash;
        if(Started||Built)throw new Exception("Legacy fixture cleanup");
    }

    private static void CheckPausedWork()
    {
        var data=Game1.MasterPlayer.modData;
        int today=Game1.Date.TotalDays;
        data[BuildKey+"plan"]="2";
        data[BuildKey+"due"]=(today+3).ToString();
        data[BuildKey+"parts/0/(O)388"]="400";
        data[BuildKey+"parts/1/(O)388"]="41";
        AdvanceBuild(today+7);
        if(Stage!=1||Pending||DeliveryStage!=1||LaunchDay()!=-1||Remaining(1,Steps[1].Parts[0])!=209)
            throw new Exception("Unfunded stage advanced or shared lumber lost");
        foreach(string key in new[]{"plan","stage","parts/1/(O)388"})data.Remove(BuildKey+key);
        data.Remove("NsTut.ValleySkills/Notes/Fishing/tidefin.build");
    }

    internal static void CheckInvalidOrders(int i)
    {
        var p=Game1.player;
        var ticket=new Order("buy",Trip.Id,i,Count:Trip.Leg,Day:Game1.Date.TotalDays);
        if(!CanOrder(p,ticket,true)||CanOrder(p,ticket with {Count=Trip.Leg+1},true)
            ||CanOrder(p,ticket with {Day=ticket.Day-1},true)||CanOrder(p,ticket with {Trip=""},true))
            throw new Exception("Refit ticket validation");
        if(ocean!.StartRefit(p,ticket,new Dictionary<string,int>())||Refit!=null)
            throw new Exception("Empty material receipt");
    }

    private static void CheckSchedule()
    {
        int start=Game1.Date.TotalDays;
        for(int day=0;day<=10;day++)
        {
            AdvanceBuild(start+day);
            AdvanceBuild(start+day);
            int expected=day<3?0:day<6?1:day<8?2:3;
            if(Built!=(day==10)||Stage!=expected||Game1.player.Money!=1000||
                day<10&&(!Pending||LaunchDay()!=start+10||CanFund(DeliveryStage)))
                throw new Exception($"Incorrect shipyard day {day}");
        }
        if(Pending||ReadBuild("launched")!=start+10||Game1.player.Items.CountId("(O)388")!=0)
            throw new Exception("Construction settlement");
        int previous=ReadBuild("farmRank");
        SetFarmRankFixture(10);
        if(FarmRank!=11||!RouteUnlocked(0)||RouteUnlocked(1)||Sea.Parts[0].Rank>FarmRank||Sea.Parts[1].Rank<=FarmRank)
            throw new Exception("Launch should unlock the coast and bronze propeller only");
        SetFarmRankFixture(previous);
    }
}
