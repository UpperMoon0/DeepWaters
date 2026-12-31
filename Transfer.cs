using System.Text.Json;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace DeepWaters;

// Only the owning screen can reliably debit its inventory. Persist one transfer
// per farmer through the same net fields as the inventory until the host replies.
internal sealed record Transfer(string Token,Order Order,Dictionary<string,int> Items);
public sealed partial class ModEntry
{
    private const string Outbox=Sea.Key+"transfer",Reply=Sea.Key+"reply/";
    private static readonly PerScreen<string> roomNotice=new(()=> "");
    private static void SubmitTransfer(Order order)
    {
        var f=Game1.player;
        if(f.modData.ContainsKey(Outbox)){Game1.showRedMessage("Waiting for the ship's ledger.");return;}
        var items=new Dictionary<string,int>();
        if((order.Action is "deposit" or "withdraw" or "undo")&&!CanUseShipBin(f))return;
        if(order.Action=="deposit")
        {
            if(order.Arg<0||order.Arg>=f.Items.Count||f.Items[order.Arg] is not StardewValley.Object item||!Ledger.Sellable(item)
               ||item.QualifiedItemId!=order.Item||order.Count<1||order.Count>item.Stack||item.Quality!=order.Quality)return;
            items[order.Item]=order.Count;
            if(item.Stack==order.Count)f.Items[order.Arg]=null;
            else item.Stack-=order.Count;
        }
        else if(order.Action=="buy")
        {
            if(!CanOrder(f,order,true))return;
            foreach(var m in Sea.Parts[order.Arg].Materials)items.Add(m.Key,m.Count);
            foreach(var pair in items)f.Items.ReduceId(pair.Key,pair.Value);
        }
        else if(order.Action=="donate")
        {
            if(!CanDeliver(f,order))return;
            var parts=Steps[order.Arg].Parts;
            if(!TryDonationCounts(order.Item,parts.Length,out var counts)||!counts.Any(n=>n>0))return;
            for(int i=0;i<parts.Length;i++)
                if(counts[i]>Remaining(order.Arg,parts[i])||counts[i]>Held(parts[i]))return;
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
            if(cmd.Action=="deposit"&&CanUseShipBin(f)&&Trip.Id==cmd.Trip
                &&cmd.Count is >0 and <=999&&cmd.Quality is 0 or 1 or 2 or 4
                &&ticket.Items.GetValueOrDefault(cmd.Item)==cmd.Count
                &&ItemRegistry.Create(cmd.Item,cmd.Count,cmd.Quality) is StardewValley.Object fish&&Ledger.Sellable(fish))
                accepted=Pack(f,fish,cmd.Count);
            if((cmd.Action is "undo" or "withdraw")&&CanUseShipBin(f)&&Trip.Id==cmd.Trip)
                accepted=Unpack(f,cmd);
            if(cmd.Action=="buy")accepted=StartRefit(f,cmd,ticket.Items);
            if(cmd.Action=="donate")RefreshConstructionUnlock();
            if(cmd.Action=="donate"&&CanDeliver(f,cmd))
                accepted=DeliverParts(f,cmd.Item,ticket.Items);
            data[key]=ticket.Token+(accepted?"+":"-");
        }
        var player=Game1.player;
        if(!player.modData.TryGetValue(Outbox,out var outgoing)||!data.TryGetValue(Reply+player.UniqueMultiplayerID,out var result))return;
        var pending=JsonSerializer.Deserialize<Transfer>(outgoing)!;
        if(!result.StartsWith(pending.Token,StringComparison.Ordinal))return;
        bool acknowledged=result.EndsWith("+",StringComparison.Ordinal);
        bool withdrawal=pending.Order.Action is "undo" or "withdraw";
        // The owning inventory may have filled since the host accepted the
        // order. Keep the original durable ticket until every return fits.
        // Never hand the only copy to a transient overflow menu.
        var returns=acknowledged
            ? withdrawal ? new[]{Shipment(pending.Order)} : Array.Empty<Item>()
            : pending.Items.Select(pair=>ItemRegistry.Create(pair.Key,pair.Value,pending.Order.Quality)).ToArray();
        if(!CanReturnItems(player,returns))
        {
            if(roomNotice.Value!=pending.Token)
            {
                roomNotice.Value=pending.Token;
                Game1.showRedMessage("Make room in your backpack to finish the ship transfer.");
            }
            return;
        }
        foreach(var item in returns) player.addItemToInventoryBool(item);
        player.modData.Remove(Outbox);
        roomNotice.Value="";
        if(acknowledged)
        {
            if(withdrawal)Game1.playSound("coin");
            if(pending.Order.Action=="deposit"){Learn("sale");Game1.playSound("Ship");}
            if(pending.Order.Action=="donate")Learn("build");
        }
        else Game1.showRedMessage(withdrawal?"That shipment is no longer available.":"The trip or order changed. Your items were returned.");
    }
    internal static bool TransferPending=>Game1.player.modData.ContainsKey(Outbox);

    private static Item Shipment(Order cmd)=>ItemRegistry.Create(cmd.Item,cmd.Count,cmd.Quality);

    // Return lots have distinct stack identities (one withdrawal, distinct
    // shipyard materials, or different parent grades). Count shared empty slots once; do not
    // individually accept two refunds that both require the same final slot.
    internal static bool CanReturnItems(Farmer f,IReadOnlyList<Item> items)
    {
        int slots=Math.Max(0,f.MaxItems-f.Items.Count)+f.Items.Take(f.MaxItems).Count(i=>i==null);
        foreach(var item in items)
        {
            int remaining=item.Stack;
            foreach(var existing in f.Items.Take(f.MaxItems))
                if(existing!=null&&existing.canStackWith(item))
                    remaining-=Math.Max(0,existing.maximumStackSize()-existing.Stack);
            if(remaining>0)
            {
                int max=Math.Max(1,item.maximumStackSize());
                slots-=(remaining+max-1)/max;
                if(slots<0)return false;
            }
        }
        return true;
    }

    // Use fisher + item + quality + sale price. A slot may have moved since the client clicked.
    private static bool Unpack(Farmer f,Order cmd)
    {
        var trip=Trip;
        long id=f.UniqueMultiplayerID;
        if(!CanUseShipBin(f)||cmd.Trip!=trip.Id||cmd.Count is <1 or >999)return false;
        var last=trip.LastPacked.GetValueOrDefault(id);
        int price=cmd.Arg;
        if(cmd.Action=="undo")
        {
            if(last==null||last.Owner!=id||last.Id!=cmd.Item||last.Count!=cmd.Count||last.Quality!=cmd.Quality)return false;
            price=last.Price;
        }
        int n=trip.Cargo.FindIndex(l=>l.Owner==id&&l.Id==cmd.Item&&l.Price==price&&l.Quality==cmd.Quality);
        if(n<0)return false;
        var lot=trip.Cargo[n];
        if(lot.Count<cmd.Count)return false;
        if(lot.Count==cmd.Count)trip.Cargo.RemoveAt(n);
        else trip.Cargo[n]=lot with {Count=lot.Count-cmd.Count};
        if(last?.Id==lot.Id&&last.Price==price&&last.Quality==lot.Quality)trip.LastPacked.Remove(id);
        Publish(trip);
        return true;
    }

    internal static int PortPrice(StardewValley.Object fish,long owner)
    {
        int sale=fish.sellToStorePrice(owner);
        return Ledger.Sellable(fish)?sale+sale/4:sale;
    }

    private static void AddCargo(Expedition trip,Lot lot)
    {
        int n=trip.Cargo.FindIndex(l=>l.Owner==lot.Owner&&l.Id==lot.Id&&l.Price==lot.Price&&l.Quality==lot.Quality);
        if(n<0)trip.Cargo.Add(lot);
        else trip.Cargo[n]=lot with {Count=trip.Cargo[n].Count+lot.Count};
    }

    private bool Pack(Farmer f,StardewValley.Object fish,int count)
    {
        var trip=Trip;
        long id=f.UniqueMultiplayerID;
        int price=PortPrice(fish,id);
        if(!CanUseShipBin(f)||!Ledger.Sellable(fish)||price<=0||count<=0||count>fish.Stack)return false;
        var lot=new Lot(id,fish.QualifiedItemId,fish.Quality,count,price);
        AddCargo(trip,lot);
        if(f==Game1.player)Learn("sale");
        trip.LastPacked[id]=lot;
        Publish(trip);
        return true;
    }
}
