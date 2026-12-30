using System.Text.Json;
using StardewModdingAPI;
using StardewValley;

namespace DeepWaters;

// Only the owning screen can reliably debit its inventory. Persist one transfer
// per farmer through the same net fields as the inventory until the host replies.
internal sealed record Transfer(string Token,Order Order,Dictionary<string,int> Items);
public sealed partial class ModEntry
{
    private const string Outbox=Sea.Key+"transfer",Reply=Sea.Key+"reply/";
    private static void SubmitTransfer(Order order)
    {
        var f=Game1.player;
        if(f.modData.ContainsKey(Outbox)){Game1.showRedMessage("Waiting for the ship's ledger.");return;}
        var items=new Dictionary<string,int>();
        if(order.Action=="deposit")
        {
            if(f.Items[order.Arg] is not StardewValley.Object item||!Ledger.Sellable(item)
               ||item.QualifiedItemId!=order.Item||item.Stack!=order.Count||item.Quality!=order.Quality)return;
            items[order.Item]=order.Count;
            f.Items[order.Arg]=null;
        }
        else
        {
            var parts=Steps[Stage].Parts.Where(p=>Remaining(p)>0).ToArray();
            var counts=order.Item.Split(',').Select(int.Parse).ToArray();
            if(parts.Length!=counts.Length)return;
            for(int i=0;i<parts.Length;i++)
                if(counts[i]>0&&parts[i].Id!="g")items.Add(parts[i].Id,counts[i]);
            foreach(var pair in items)f.Items.ReduceId(pair.Key,pair.Value);
        }
        f.modData[Outbox]=JsonSerializer.Serialize(new Transfer(Guid.NewGuid().ToString("N"),order,items));
    }

    private void SyncTransfers()
    {
        var data=Game1.MasterPlayer.modData;
        if(Context.IsMainPlayer)
        foreach(var f in Game1.getOnlineFarmers())
        {
            if(f==Game1.player||!f.modData.TryGetValue(Outbox,out var raw))continue;
            var ticket=JsonSerializer.Deserialize<Transfer>(raw)!;
            var key=Reply+f.UniqueMultiplayerID;
            if(data.TryGetValue(key,out var reply)&&reply.StartsWith(ticket.Token,StringComparison.Ordinal))continue;
            var cmd=ticket.Order;
            bool accepted=false;
            if(cmd.Action=="deposit"&&AtBin(f)&&Trip.Id==cmd.Trip&&Trip.Includes(f.UniqueMultiplayerID)
                &&cmd.Count is >0 and <=999&&cmd.Quality is 0 or 1 or 2 or 4
                &&ticket.Items.GetValueOrDefault(cmd.Item)==cmd.Count
                &&ItemRegistry.Create(cmd.Item,cmd.Count,cmd.Quality) is StardewValley.Object fish&&Ledger.Sellable(fish))
                accepted=Pack(f,fish);
            if(cmd.Action=="donate"&&!Built&&!Pending&&Stage==cmd.Arg&&Level(f)>=10)
                accepted=DeliverParts(f,cmd.Item,ticket.Items);
            data[key]=ticket.Token+(accepted?"+":"-");
        }
        var player=Game1.player;
        if(!player.modData.TryGetValue(Outbox,out var outgoing)||!data.TryGetValue(Reply+player.UniqueMultiplayerID,out var result))return;
        var pending=JsonSerializer.Deserialize<Transfer>(outgoing)!;
        if(!result.StartsWith(pending.Token,StringComparison.Ordinal))return;
        player.modData.Remove(Outbox);
        if(result.EndsWith("-"))
        {
            foreach(var pair in pending.Items)
                player.addItemByMenuIfNecessary(ItemRegistry.Create(pair.Key,pair.Value,pending.Order.Quality));
            Game1.showRedMessage("The trip or order changed. Your items were returned.");
        }
    }
    private bool Pack(Farmer f,StardewValley.Object fish)
    {
        var trip=Trip;
        long id=f.UniqueMultiplayerID;
        int price=fish.sellToStorePrice(id);
        if(price<=0||fish.Stack<=0)return false;
        var lot=new Lot(id,fish.QualifiedItemId,fish.Quality,fish.Stack,price);
        int n=trip.Cargo.FindIndex(l=>l.Owner==id&&l.Id==lot.Id&&l.Price==price&&l.Quality==lot.Quality);
        if(n<0)trip.Cargo.Add(lot);
        else trip.Cargo[n]=lot with {Count=trip.Cargo[n].Count+lot.Count};
        Publish(trip);
        Notice(f,$"Packed {lot.Count} {fish.DisplayName} for the return sale.");
        return true;
    }
}
