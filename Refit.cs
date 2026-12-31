using StardewModdingAPI;
using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    // A work order belongs to the farm, not a voyage or the paying farmer.
    // Store both fields together so clients never see half a reservation.
    private const string RefitKey=BuildKey+"refit";
    internal static (int Part,int Due)? Refit
    {
        get
        {
            if(!Game1.MasterPlayer.modData.TryGetValue(RefitKey,out string? raw))return null;
            var fields=raw.Split(':');
            return fields.Length==2&&int.TryParse(fields[0],out int part)&&part>=0&&part<Sea.Parts.Length&&
                int.TryParse(fields[1],out int due)&&due>0?(part,due):null;
        }
    }

    internal static string? YardHold=>Refit is {} job?$"{Sea.Parts[job.Part].Name} ready: {BuildDate(job.Due)}":null;

    internal static string? RefitBlocker(Farmer f,int part,bool checkInventory=true)
    {
        var trip=Trip;
        if(!Built||!OnShip(f)||trip.Area>=0)return "Return to port to install upgrades.";
        if(Refit!=null)return YardHold;
        if(trip.Course!=null||trip.Departure!=null)return "Wait for the current route decision.";
        if(Shared("part"+part)=="1")return "Installed for the whole farm.";
        var gear=Sea.Parts[part];
        if(FarmRank<gear.Rank)return $"Requires farm Fishing {gear.Rank}.";
        if(f.Money<gear.Cost)return $"Need {gear.Cost-f.Money:N0}g more.";
        if(checkInventory&&gear.Materials.Any(m=>f.Items.CountId(m.Key)<m.Count))return "Bring the missing materials.";
        return null;
    }

    private static bool CanOrder(Farmer f,Order order,bool inventory)
        =>order.Action=="buy"&&order.Day==Game1.Date.TotalDays&&order.Trip==Trip.Id&&order.Count==Trip.Leg&&
          order.Arg>=0&&order.Arg<Sea.Parts.Length&&order.Quality==0&&RefitBlocker(f,order.Arg,inventory)==null;

    private bool StartRefit(Farmer f,Order order,Dictionary<string,int>? paid=null)
    {
        if(!Context.IsMainPlayer||!CanOrder(f,order,paid==null))return false;
        var gear=Sea.Parts[order.Arg];
        if(paid!=null)
        {
            // Remote inventory is held by the existing owner-side transfer.
            // A competing order is rejected and the owner gets a full refund.
            if(paid.Count!=gear.Materials.Length||gear.Materials.Any(m=>paid.GetValueOrDefault(m.Key)!=m.Count))
                return false;
        }
        else foreach(var m in gear.Materials)f.Items.ReduceId(m.Key,m.Count);
        f._money-=gear.Cost;
        Game1.MasterPlayer.modData[RefitKey]=$"{order.Arg}:{Game1.Date.TotalDays+gear.Nights}";
        Notice(f,YardHold!);
        return true;
    }

    internal static void AdvanceRefit(int today)
    {
        if(!Context.IsMainPlayer||!Built||Refit is not {} job||today<job.Due)return;
        var data=Game1.MasterPlayer.modData;
        data[Sea.Key+"part"+job.Part]="1";
        data.Remove(RefitKey);
    }
}
