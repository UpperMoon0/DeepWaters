using System.Text.Json;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Tools;
using Microsoft.Xna.Framework;

namespace DeepWaters;

internal sealed record Lot(long Owner,string Id,int Quality,int Count,int Price);
internal sealed class Expedition
{
    public string Id {get;set;}="";
    // One identity for each continuous port residency. It remains stable
    // while the first/concurrent sailors reserve seats, and rotates when the
    // port voyage is cancelled or the ship returns.
    public string PortEpoch {get;set;}="";
    public Dictionary<long,int> JoinSequence {get;set;}=new();
    public Dictionary<long,int> SeatSequence {get;set;}=new();
    public int Started {get;set;}
    public int Site {get;set;} // Legacy three-site save index.
    public int? Region {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public int Area=>Id==""?-1:Region??Site/3;
    public int Leg {get;set;}
    public long Navigator {get;set;}
    public string NavigationRequest {get;set;}="";
    public int Energy {get;set;}
    public List<long> Crew {get;set;}=new();
    // Crew is the current connected roster. Participants survive departure
    // and disconnect for cargo ownership and one final settlement receipt.
    public List<long> Participants {get;set;}=new();
    public List<long> Embarking {get;set;}=new();
    public List<long> Resuming {get;set;}=new();
    public PortDeparture? Departure {get;set;}
    public List<Lot> Cargo {get;set;}=new();
    public Dictionary<long,Lot> LastPacked {get;set;}=new();
    public int Days {get;set;}
    public bool Separate {get;set;}
    public bool Includes(long id)=>Crew.Contains(id);
}
internal sealed record Fare(string Token,int Energy);
internal sealed record SailReply(string Token,bool Accepted,string Reason,int Sequence=0);
internal sealed record PortDeparture(Order Order,long Captain,List<long> Crew);
internal sealed class SailHistory
{
    public int Highest {get;set;}
    public List<SailReply> Recent {get;set;}=new();
}
internal sealed record Order(string Action,string Trip,int Arg=0,string Item="",int Quality=0,int Count=0,int Day=0);

public sealed partial class ModEntry
{
    internal const string Cabin=Boat+"_Cabin";
    private const string TripKey=Sea.Key+"expedition",Receipt=Sea.Key+"receipt/",FareKey=Sea.Key+"fare/",PaidFare=Sea.Key+"paidPassage",ReadyKey=Sea.Key+"crew-ready",SailReplyKey=Sea.Key+"sail-reply/",SailHistoryKey=Sea.Key+"sail-history/",SailSequenceKey=Sea.Key+"sail-sequence";
    private static readonly PerScreen<string> rawTrip=new(()=>"");
    private static readonly PerScreen<Expedition> snapshot=new(()=>new());
    private static readonly PerScreen<bool> resume=new(()=>false);
    private static readonly PerScreen<string> pendingReceiptAck=new(()=>"");
    private static readonly PerScreen<string> arrivedTrip=new(()=>"");
    private static readonly PerScreen<string> departureNotice=new(()=>"");
    private static readonly PerScreen<Dictionary<long,long>> arrivalDeadlines=new(()=>new());
    private static readonly PerScreen<HashSet<long>> awaitingReconnect=new(()=>new());
    private static readonly PerScreen<long> portDepartureDeadline=new(()=>0);
    private const long PortDepartureGraceMs=15000;
    // Network/warping and save-load handoffs are asynchronous. Give an
    // explicitly authorized embarkation a bounded time to reach the deck.
    private const long ArrivalGraceMs=30000;
    internal static bool Aboard(string name)=>name==Boat||name==Cabin;
    internal static bool AtSea(Farmer farmer)=>Trip.Area>=0&&Trip.Includes(farmer.UniqueMultiplayerID)
        &&farmer.currentLocation is {} map&&Aboard(map.Name);
    internal static string Shared(string k)=>Game1.MasterPlayer.modData.TryGetValue(Sea.Key+k,out var v)?v:"";
    internal static Expedition Trip
    {
        get
        {
            string raw=Shared("expedition");
            if(raw!=rawTrip.Value)
            {
                snapshot.Value=raw==""?new():JsonSerializer.Deserialize<Expedition>(raw)!;
                rawTrip.Value=raw;
            }
            return snapshot.Value;
        }
    }
    private static void MarkParticipants(Expedition trip)
    {
        foreach(long id in trip.Crew.Concat(trip.Cargo.Select(l=>l.Owner)))
            if(!trip.Participants.Contains(id))trip.Participants.Add(id);
    }

    private static void ArmArrival(Expedition trip,IEnumerable<long> ids)
    {
        trip.Embarking=ids.Distinct().ToList();
        trip.Resuming.Clear();
        arrivalDeadlines.Value.Clear();
        awaitingReconnect.Value.Clear();
        foreach(long id in trip.Embarking)
            arrivalDeadlines.Value[id]=Environment.TickCount64+ArrivalGraceMs;
    }

    private static void PrepareResume()
    {
        if(!Context.IsMainPlayer||Trip.Id==""||Trip.Area<0)return;
        var trip=Trip;
        MarkParticipants(trip);
        // Saved crew may not be represented in the online list yet when the
        // host loads the world or the new day begins. Reserve their existing
        // seats for the bounded resume handoff; this is not a new offshore join.
        ArmArrival(trip,trip.Crew);
        trip.Resuming=trip.Crew.ToList();
        awaitingReconnect.Value.UnionWith(trip.Crew);
        Publish(trip);
    }

    private static bool WaitingForArrival(long id)
    {
        if(!arrivalDeadlines.Value.TryGetValue(id,out long deadline))
            arrivalDeadlines.Value[id]=deadline=Environment.TickCount64+ArrivalGraceMs;
        return Environment.TickCount64<deadline;
    }

    private static void ReconcileCrew()
    {
        if(!Context.IsMainPlayer)return;
        var trip=Trip;
        if(trip.Id=="")return;
        var online=Game1.getOnlineFarmers().ToDictionary(f=>f.UniqueMultiplayerID);
        int oldParticipants=trip.Participants.Count;
        if(trip.Area>=0||trip.Cargo.Count>0)MarkParticipants(trip);
        bool changed=oldParticipants!=trip.Participants.Count;
        foreach(long id in trip.Crew.ToArray())
        {
            if(online.TryGetValue(id,out var farmer))
            {
                awaitingReconnect.Value.Remove(id);
                // The host's own event/map transition can temporarily obscure
                // their local location. Preserve THAT seat, but continue
                // reconciling every other farmer independently.
                if(id==Game1.MasterPlayer.UniqueMultiplayerID&&(Game1.currentLocation==null
                    ||Game1.locationRequest!=null||Game1.fadeToBlack||Game1.eventUp))continue;
                string? location=farmer.currentLocation?.Name;
                if(trip.Area<0)
                {
                    if(location=="Beach"||location!=null&&Aboard(location))continue;
                    if(location==null&&WaitingForArrival(id))continue;
                }
                else
                {
                    if(location!=null&&Aboard(location))
                    {
                        // Resume destination is explicitly host-authorized,
                        // independent of a guest's local SaveLoaded timing.
                        // A saved deck location may still need the cabin warp.
                        if(location!=Cabin&&trip.Resuming.Contains(id)&&WaitingForArrival(id))continue;
                        if(trip.Resuming.Remove(id))changed=true;
                        if(trip.Embarking.Remove(id))changed=true;
                        arrivalDeadlines.Value.Remove(id);
                        continue;
                    }
                    if((trip.Embarking.Contains(id)||location==null)&&WaitingForArrival(id))continue;
                }
            }
            else if(awaitingReconnect.Value.Contains(id)&&trip.Embarking.Contains(id)&&WaitingForArrival(id))
                continue;
            // Outside a bounded load/night resume, a disconnected or departed
            // crew member cannot join offshore. Accepted cargo remains durable.
            if(trip.Embarking.Contains(id)&&online.TryGetValue(id,out var delayed))
                ocean?.Notice(delayed,"Your boarding reservation expired. Wait for the Tidefin to return.");
            trip.Crew.Remove(id);
            trip.SeatSequence.Remove(id);
            trip.Embarking.Remove(id);
            trip.Resuming.Remove(id);
            arrivalDeadlines.Value.Remove(id);
            awaitingReconnect.Value.Remove(id);
            changed=true;
        }
        if(trip.Crew.Count==0)
        {
            if(trip.Area>=0||trip.Cargo.Count>0)Settle(trip);
            else ResetVoyageAtPort();
            arrivalDeadlines.Value.Clear();
            awaitingReconnect.Value.Clear();
        }
        else if(changed)Publish(trip);
    }

    private static void Publish(Expedition trip)
    {
        Game1.MasterPlayer.modData[TripKey]=JsonSerializer.Serialize(trip);
    }

    private static void EnsurePortEpoch()
    {
        if(!Context.IsMainPlayer||Trip.PortEpoch!="")return;
        var trip=Trip;
        trip.PortEpoch=Guid.NewGuid().ToString("N");
        Publish(trip);
    }

    private static void ResetVoyageAtPort()
    {
        CancelPortDeparture("Departure cancelled; no sailors remain.");
        Publish(new(){PortEpoch=Guid.NewGuid().ToString("N")});
    }
    private static Fare? PendingFare(long id)
        =>Game1.MasterPlayer.modData.TryGetValue(FareKey+id,out var raw)?JsonSerializer.Deserialize<Fare>(raw):null;

    private static bool FarePaid(Farmer farmer,Fare fare)
        =>farmer.modData.TryGetValue(PaidFare,out var previous)&&previous==fare.Token;

    // Migrate a development save with the former single latest-leg record.
    // Every new accepted leg records its own per-owner ticket before publishing.
    private static void PreserveLegacyFare(Expedition trip)
    {
        if(trip.Id!=""&&trip.Leg>0&&trip.Navigator!=0&&PendingFare(trip.Navigator)==null)
            Game1.MasterPlayer.modData[FareKey+trip.Navigator]=JsonSerializer.Serialize(new Fare(trip.Id+"/"+trip.Leg,trip.Energy));
    }

    internal static void PayPassage()
    {
        var player=Game1.player;
        var fare=PendingFare(player.UniqueMultiplayerID);
        if(fare==null||FarePaid(player,fare))return;
        player.Stamina=Math.Max(0,player.Stamina-fare.Energy);
        player.modData[PaidFare]=fare.Token;
    }

    private static bool LocallyReady(Expedition trip)
        =>trip.Area<0&&trip.Includes(Game1.player.UniqueMultiplayerID)
            &&(Game1.currentLocation?.Name=="Beach"||Aboard(Game1.currentLocation?.Name??""))
            &&Active.Value!=null&&!Game1.player.UsingTool&&!Game1.fadeToBlack&&!Game1.eventUp
            &&Game1.locationRequest==null&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value);

    private static void AdvertiseDepartureReadiness()
    {
        var data=Game1.player.modData;
        var trip=Trip;
        if(LocallyReady(trip))
        {
            if(!data.TryGetValue(ReadyKey,out var previous)||previous!=trip.Id)data[ReadyKey]=trip.Id;
        }
        else data.Remove(ReadyKey);
    }

    private static string? DepartureBlocker(Expedition trip)
    {
        var online=Game1.getOnlineFarmers().ToDictionary(f=>f.UniqueMultiplayerID);
        foreach(long id in trip.Crew)
        {
            if(!online.TryGetValue(id,out var f))return "a disconnected sailor";
            bool ready=f.currentLocation is {} map&&Aboard(map.Name)&&!f.UsingTool||
                (f==Game1.player?LocallyReady(trip):
                    f.modData.TryGetValue(ReadyKey,out var token)&&token==trip.Id
                    &&f.currentLocation?.Name=="Beach"&&!f.UsingTool);
            if(!ready)return f.Name;
        }
        return null;
    }

    private static long Captain(Expedition trip)=>trip.Crew.FirstOrDefault(id=>Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==id));
    internal static bool AtHelm=>Captain(Trip)==Game1.player.UniqueMultiplayerID;
    internal static void Send(string action,int arg=0,string item="",int quality=0,int count=0)
    {
        if(action=="sail")
        {Dispatch(CreateSailOrder(arg,item==""?Guid.NewGuid().ToString("N"):item));return;}
        if(action=="join")
        {
            if(Context.IsMainPlayer)EnsurePortEpoch();
            if(Trip.PortEpoch==""){Game1.showRedMessage("The port is synchronizing. Check the gangway again.");return;}
            Dispatch(CreateJoinOrder());
            return;
        }
        if(action=="cancelBoarding")quality=Trip.SeatSequence.GetValueOrDefault(Game1.player.UniqueMultiplayerID);
        Dispatch(new Order(action,Trip.Id,arg,item,quality,count,Game1.Date.TotalDays));
    }
    private static SailHistory ReadSailHistory(long id)
        =>Game1.MasterPlayer.modData.TryGetValue(SailHistoryKey+id,out var raw)?JsonSerializer.Deserialize<SailHistory>(raw)??new():new();

    private static int NextCommandSequence()
    {
        var player=Game1.player;
        int local=player.modData.TryGetValue(SailSequenceKey,out var raw)&&int.TryParse(raw,out int parsed)?Math.Max(0,parsed):0;
        // A reconnect recovers sequence from host state; local storage covers in-flight requests.
        int highest=Math.Max(ReadSailHistory(player.UniqueMultiplayerID).Highest,Trip.JoinSequence.GetValueOrDefault(player.UniqueMultiplayerID));
        int sequence=checked(Math.Max(local,highest)+1);
        player.modData[SailSequenceKey]=sequence.ToString();
        return sequence;
    }

    internal static Order CreateSailOrder(int destination,string token)
        =>new("sail",Trip.Id,destination,token,Quality:NextCommandSequence(),Count:Trip.Leg,Day:Game1.Date.TotalDays);

    private static Order CreateJoinOrder()
        =>new("join",Trip.Id,Item:Trip.PortEpoch,Quality:NextCommandSequence(),Day:Game1.Date.TotalDays);
    internal static void Dispatch(Order order)
    {
        if(Context.IsMainPlayer)ocean!.Execute(Game1.player,order);
        else if(order.Action is "deposit" or "donate" or "undo" or "withdraw")SubmitTransfer(order);
        else ocean!.Helper.Multiplayer.SendMessage(order,"crew",new[]{ocean.ModManifest.UniqueID},new[]{Game1.MasterPlayer.UniqueMultiplayerID});
    }
    internal static SailReply? ReadSailReply(long id)
        =>Game1.MasterPlayer.modData.TryGetValue(SailReplyKey+id,out var raw)?JsonSerializer.Deserialize<SailReply>(raw):null;
    private ChartLayout routes=null!;
    private void InstallCrew()
    {
        routes=Helper.Data.ReadJsonFile<ChartLayout>("assets/chart.json")!;
        Helper.Events.Multiplayer.ModMessageReceived+=(_,e)=>{
            if(e.FromModID!=ModManifest.UniqueID||!Context.IsWorldReady)return;
            if(e.Type=="crew"&&Context.IsMainPlayer&&Game1.getOnlineFarmers().FirstOrDefault(f=>f.UniqueMultiplayerID==e.FromPlayerID) is {} who)
                Execute(who,e.ReadAs<Order>());
            if(e.Type=="notice"&&e.FromPlayerID==Game1.MasterPlayer.UniqueMultiplayerID)
                Game1.addHUDMessage(new HUDMessage(e.ReadAs<string>(),2));
        };
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            resume.Value=false;pendingReceiptAck.Value="";arrivedTrip.Value="";departureNotice.Value="";arrivalDeadlines.Value.Clear();awaitingReconnect.Value.Clear();
            rawTrip.Value="";snapshot.Value=new();portDepartureDeadline.Value=0;
        };
        Helper.Events.GameLoop.SaveLoaded+=(_,_)=>{resume.Value=true;arrivedTrip.Value="";EnsurePortEpoch();PrepareResume();};
        Helper.Events.GameLoop.DayEnding+=(_,_)=>{if(Context.IsMainPlayer)ReconcileCrew();};
        Helper.Events.GameLoop.DayStarted+=(_,_)=>{Voyage.LivewellMorning();Active.Value=null;resume.Value=true;arrivedTrip.Value="";EnsurePortEpoch();PrepareResume();};
        Helper.Events.GameLoop.UpdateTicked+=(_,e)=>{
            if(!Context.IsWorldReady||Game1.MasterPlayer==null||Game1.player==null)return;
            AdvertiseDepartureReadiness();
            bool localTransition=Game1.currentLocation==null||Game1.locationRequest!=null||Game1.fadeToBlack||Game1.eventUp;
            // Settle host-owned membership independently of the host's local
            // dialogue/event/fade. When stable, process transfers FIRST so
            // genuinely accepted cargo is included in the final settlement.
            if(!localTransition)SyncTransfers();
            if(Context.IsMainPlayer){EnsurePortEpoch();PreserveLegacyFare(Trip);ReconcileCrew();ProgressPortDeparture();}
            if(localTransition||Game1.currentLocation==null)return;
            PayPassage();
            Active.Value?.UpdateSailingRequest();
            var player=Game1.player;
            long id=player.UniqueMultiplayerID;
            var trip=Trip;
            bool aboard=Aboard(Game1.currentLocation.Name);
            if(trip.Includes(id))
            {
                // A reconnect or overnight reset can put a waiting sailor back
                // home. Release that seat even when the pier is inaccessible.
                if(!aboard && trip.Area<0 && Game1.currentLocation.Name!="Beach")
                {
                    if(e.IsMultipleOf(30))Send("cancelBoarding");
                    return;
                }
                bool resuming=trip.Area>=0&&trip.Resuming.Contains(id)&&trip.Embarking.Contains(id)
                    &&Game1.currentLocation.Name!=Cabin;
                if(aboard&&!resuming)arrivedTrip.Value=trip.Id;
                bool joining=resuming||trip.Area>=0&&!aboard&&arrivedTrip.Value!=trip.Id
                    &&trip.Embarking.Contains(id)&&Game1.currentLocation.Name=="Beach";
                if(trip.Area>=0&&!aboard&&!joining)
                {
                    // Wait for the host to remove the departed seat. Do not
                    // reopen a chart or teleport a former sailor from shore.
                    if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                    Active.Value=null;
                    return;
                }
                if(joining&&(player.UsingTool||!Context.IsPlayerFree&&Game1.activeClickableMenu!=Active.Value))
                {
                    if(departureNotice.Value!=trip.Id)
                    {
                        Game1.addHUDMessage(new HUDMessage("The Tidefin is leaving; finish your current action to board.",2));
                        departureNotice.Value=trip.Id;
                    }
                    return;
                }
                if(Active.Value==null)
                {
                    if(!Context.IsPlayerFree)return;
                    Active.Value=new Voyage(api,Helper);
                    if(!aboard&&trip.Area<0)Active.Value.OpenChart();
                }
                if(trip.Area<0&&trip.Departure!=null)
                {
                    // The ship remains at PORT until the host actually sees
                    // every reserved passenger aboard. A stale ReadyKey can
                    // only start this staging phase, not send the ship away.
                    if(!aboard&&Game1.currentLocation.Name=="Beach")
                    {
                        if(!player.UsingTool&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value))
                        {
                            if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                            Game1.warpFarmer(Boat,24,18,2);
                        }
                        else if(departureNotice.Value!=trip.Departure.Order.Item)
                        {
                            Game1.addHUDMessage(new HUDMessage("The captain is waiting. Finish your menu or action to board.",2));
                            departureNotice.Value=trip.Departure.Order.Item;
                        }
                    }
                    return;
                }
                if(trip.Area<0&&aboard)
                {
                    // A cancelled/expired reservation puts staged sailors
                    // back at the pier. Do not close unrelated active menus.
                    if(!player.UsingTool&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value))
                    {
                        if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                        Active.Value=null;
                        Game1.warpFarmer("Beach",43,35,1);
                    }
                    return;
                }
                if(joining&&!player.UsingTool&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value))
                {
                    if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                    if(resuming)Game1.warpFarmer(Cabin,4,8,1);
                    else Game1.warpFarmer(Boat,24,18,2);
                    // Sync the destination after the actual warp completes.
                    return;
                }
                if(aboard||trip.Area<0)Active.Value.SyncSite(trip.Area);
                resume.Value=false;
                return;
            }
            resume.Value=false;arrivedTrip.Value="";departureNotice.Value="";
            if(aboard||Active.Value!=null)
            {
                if(Game1.activeClickableMenu is Voyage or Ledger or ShipBinMenu)Game1.exitActiveMenu();
                if(!Context.IsPlayerFree||player.UsingTool)return;
                Active.Value=null;
                if(aboard){Game1.warpFarmer("Beach",43,35,2);return;}
            }
            ProcessReceipts(e.IsMultipleOf(30),e.IsMultipleOf(10));
        };
    }

    internal static void AcknowledgeReceipt(string expeditionId)
    {
        pendingReceiptAck.Value=expeditionId;
        Send("ack",item:expeditionId);
    }

    // Closing a report is an idempotent acknowledgement, not a sale. Retry
    // until the replicated host receipt clears. If no close was acknowledged,
    // present the report again when the player is free (including after reload).
    private static void ProcessReceipts(bool retry,bool display)
    {
        var key=Receipt+Game1.player.UniqueMultiplayerID;
        if(!Game1.MasterPlayer.modData.TryGetValue(key,out var raw)||raw=="")
        {pendingReceiptAck.Value="";return;}
        var report=JsonSerializer.Deserialize<Expedition>(raw);
        if(report==null||report.Id=="")return;
        if(pendingReceiptAck.Value==report.Id)
        {
            if(retry)Send("ack",item:report.Id);
            return;
        }
        pendingReceiptAck.Value="";
        if(display&&Context.IsPlayerFree)Game1.activeClickableMenu=new Ledger(report);
    }

    private void Notice(Farmer f,string text)
    {
        if(f==Game1.player)Game1.addHUDMessage(new HUDMessage(text,2));
        else Helper.Multiplayer.SendMessage(text,"notice",new[]{ModManifest.UniqueID},new[]{f.UniqueMultiplayerID});
    }
    private static int Level(Farmer f)
    {
        int xp=f.experiencePoints[1],threshold=15000,rank=10;
        if(xp<threshold)return f.fishingLevel.Value;
        while(rank<20 && xp>=(threshold+=5000+500*(rank-10)))rank++;
        return rank;
    }
    private static bool Close(Farmer f,Rectangle area)
    {
        area.Inflate(1,1);
        return area.Contains(f.TilePoint);
    }
    private static bool AtPier(Farmer f)
        =>f.currentLocation is {} map&&map.Name=="Beach"&&Close(f,Gangway)&&ClearBerth(map)&&!Game1.isFestival()
            &&!(Game1.currentSeason=="winter"&&Game1.dayOfMonth is >=15 and <=17);
    // Only the host mutates ship state. Revalidate the sender, trip and actual
    // stack on receipt, including the local captain's requests.
    private void Execute(Farmer f,Order cmd)
    {
        if(!Context.IsMainPlayer)return;
        long id=f.UniqueMultiplayerID;
        var data=Game1.MasterPlayer.modData;
        // Receipt identity and authenticated sender are sufficient; delayed
        // acknowledgements remain valid across day changes and map warps.
        if(cmd.Action=="ack")
        {
            if(data.TryGetValue(Receipt+id,out var raw)&&JsonSerializer.Deserialize<Expedition>(raw)?.Id==cmd.Item)
                data.Remove(Receipt+id);
            return;
        }
        if(cmd.Action=="sail"){ExecuteSail(f,cmd);return;}
        if(cmd.Day!=Game1.Date.TotalDays)return;
        var trip=Trip;
        var map=f.currentLocation;
        if(map==null)return;
        bool pier=AtPier(f);
        if(cmd.Action=="donate")
        {
            RefreshConstructionUnlock();
            if(f==Game1.player&&CanDeliver(f,cmd))DeliverParts(f,cmd.Item);
            return;
        }
        if(!Built)return;
        RefreshConstructionUnlock();
        if(cmd.Action=="join")
        {
            if(trip.Id!=""&&trip.Area>=0){Notice(f,"The Tidefin is at sea. Wait for it to return.");return;}
            // Joining an empty port and joining its first newly created trip
            // are the same residency. A delayed request from a prior one
            // cannot reserve a seat or resurrect a cancelled trip.
            if(cmd.Item==""||cmd.Item!=trip.PortEpoch||cmd.Trip!=""&&cmd.Trip!=trip.Id)
            {Notice(f,"The port changed. Check the gangway again.");return;}
            if(cmd.Quality<=0||cmd.Quality<=trip.JoinSequence.GetValueOrDefault(id))return;
            trip.JoinSequence[id]=cmd.Quality;
            Publish(trip); // retain terminal admission even when already seated or rejected
            if(trip.Includes(id))return;
            if(!pier){Notice(f,"Stand at the clear gangway to board.");return;}
            if(trip.Departure!=null){Notice(f,"The crew is boarding. Wait for this departure to finish.");return;}
            if(data.ContainsKey(Receipt+id)){Notice(f,"Close your last trip report first.");return;}
            if(trip.Crew.Count==0)trip=new(){PortEpoch=trip.PortEpoch,JoinSequence=trip.JoinSequence,Region=-1,Id=Guid.NewGuid().ToString("N"),Started=Game1.Date.TotalDays};
            trip.Crew.Add(id);
            trip.SeatSequence[id]=cmd.Quality;
            Publish(trip);
            if(f==Game1.player)
            {
                resume.Value=false;
                (Active.Value=new Voyage(api,Helper)).OpenChart();
            }
            return;
        }
        if(trip.Id!=cmd.Trip||!trip.Includes(id))return;
        // A passenger may have reconnected at home or the berth may now be
        // obstructed. They can still relinquish their own unlaunched seat.
        if(cmd.Action=="cancelBoarding")
        {
            // A delayed cancellation must not remove a later seat in the same port residency.
            if(trip.Area>=0||trip.Cargo.Count!=0||cmd.Quality!=trip.SeatSequence.GetValueOrDefault(id))return;
            trip.Crew.Remove(id);
            trip.SeatSequence.Remove(id);
            trip.Embarking.Remove(id);
            trip.Resuming.Remove(id);
            arrivalDeadlines.Value.Remove(id);
            if(trip.Crew.Count==0)ResetVoyageAtPort();
            else Publish(trip);
            return;
        }
        if((trip.Area>=0||!pier)&&!Aboard(map.Name))return;
        switch(cmd.Action)
        {
            case "withdraw":
            case "undo":
                if(f==Game1.player&&cmd.Count is >0 and <=999&&cmd.Quality is 0 or 1 or 2 or 4)
                {
                    var item=Shipment(cmd);
                    if(!CanReturnItems(f,new[]{item})){Game1.showRedMessage("Make room in your backpack first.");return;}
                    if(Unpack(f,cmd)){f.addItemToInventoryBool(item);Game1.playSound("coin");}
                }
                break;
            case "deposit":
                if(f!=Game1.player||!CanUseShipBin(f)||cmd.Arg<0||cmd.Arg>=f.Items.Count
                    ||f.Items[cmd.Arg] is not StardewValley.Object fish||!Ledger.Sellable(fish)
                    ||fish.QualifiedItemId!=cmd.Item||fish.Quality!=cmd.Quality||cmd.Count<1||cmd.Count>fish.Stack)return;
                if(Pack(f,fish,cmd.Count))
                {
                    if(cmd.Count==fish.Stack)f.Items[cmd.Arg]=null;
                    else fish.Stack-=cmd.Count;
                    Game1.playSound("Ship");
                }
                break;
            case "buy":
                if(cmd.Arg<0||cmd.Arg>=Sea.Parts.Length||Shared("part"+cmd.Arg)=="1")return;
                var part=Sea.Parts[cmd.Arg];
                if(FarmRank<part.Rank||f.Money<part.Cost)return;
                f._money-=part.Cost;
                data[Sea.Key+"part"+cmd.Arg]="1";
                Notice(f,part.Name+" installed.");
                break;
            case "return":
                if(trip.Area<0)return;
                if(Captain(trip)!=id){Notice(f,"Only the captain can bring the Tidefin home.");return;}
                if(Game1.getOnlineFarmers().Any(p=>trip.Includes(p.UniqueMultiplayerID)&&(p.UsingTool||p.timeWentToBed.Value>0||p.modData.ContainsKey(Outbox))))
                {Notice(f,"Wait for the crew to finish fishing or leave bed.");return;}
                Settle(trip);
                break;
        }
    }
    private static void PublishSailReply(long id,SailReply reply)
        =>Game1.MasterPlayer.modData[SailReplyKey+id]=JsonSerializer.Serialize(reply);

    private static void RecordSailReply(long id,Order cmd,bool accepted,string reason="")
    {
        var data=Game1.MasterPlayer.modData;
        var history=ReadSailHistory(id);
        if(history.Recent.FirstOrDefault(r=>r.Token==cmd.Item) is {} prior)
        {PublishSailReply(id,prior);return;}
        var terminal=new SailReply(cmd.Item,accepted,reason,cmd.Quality);
        history.Highest=Math.Max(history.Highest,cmd.Quality);
        history.Recent.Add(terminal);
        const int ReplyWindow=32;
        if(history.Recent.Count>ReplyWindow)history.Recent.RemoveRange(0,history.Recent.Count-ReplyWindow);
        data[SailHistoryKey+id]=JsonSerializer.Serialize(history);
        PublishSailReply(id,terminal);
    }

    private static bool AllCrewAboard(Expedition trip)
    {
        var online=Game1.getOnlineFarmers().ToDictionary(f=>f.UniqueMultiplayerID);
        return trip.Crew.Count>0&&trip.Crew.All(id=>online.TryGetValue(id,out var f)
            &&f.currentLocation is {} map&&Aboard(map.Name)&&!f.UsingTool);
    }

    private static void CancelPortDeparture(string reason)
    {
        var trip=Trip;
        if(trip.Departure is not {} pending)return;
        RecordSailReply(pending.Captain,pending.Order,false,reason);
        trip.Departure=null;
        portDepartureDeadline.Value=0;
        Publish(trip);
    }

    private void ProgressPortDeparture()
    {
        var trip=Trip;
        if(trip.Departure is not {} departure)return;
        if(portDepartureDeadline.Value==0)
        {
            CancelPortDeparture("Boarding reservation expired while the world was being loaded.");
            return;
        }
        if(trip.Area>=0||departure.Order.Day!=Game1.Date.TotalDays||
            !trip.Crew.SequenceEqual(departure.Crew)||Captain(trip)!=departure.Captain)
        {CancelPortDeparture("The crew changed. Set course again.");return;}
        if(Environment.TickCount64>=portDepartureDeadline.Value)
        {CancelPortDeparture("A sailor was not ready to board. The Tidefin remains at port.");return;}
        if(!AllCrewAboard(trip))return;
        var captain=Game1.getOnlineFarmers().FirstOrDefault(f=>f.UniqueMultiplayerID==departure.Captain);
        if(captain==null){CancelPortDeparture("The captain disconnected.");return;}
        ExecuteSail(captain,departure.Order,true);
    }

    private void ExecuteSail(Farmer f,Order cmd,bool finalizeDeparture=false)
    {
        long id=f.UniqueMultiplayerID;
        var data=Game1.MasterPlayer.modData;
        var trip=Trip;
        if(!Guid.TryParseExact(cmd.Item,"N",out _)||cmd.Quality<=0)return;
        var history=ReadSailHistory(id);
        bool reserved=trip.Departure?.Order.Item==cmd.Item&&trip.Departure.Captain==id;
        void Reply(bool accepted,string reason="")
        {
            RecordSailReply(id,cmd,accepted,reason);
            if(reserved)
            {
                trip.Departure=null;
                portDepartureDeadline.Value=0;
                Publish(trip);
            }
        }
        // A rejected request cannot become accepted later when its blocker
        // clears, even if newer replies overwrite the outbound response.
        if(history.Recent.FirstOrDefault(r=>r.Token==cmd.Item) is {} previous)
        {PublishSailReply(id,previous);return;}
        if(reserved&&!finalizeDeparture)return; // same reservation, not yet terminal
        if(!reserved&&cmd.Quality<=history.Highest)
        {PublishSailReply(id,new SailReply(cmd.Item,false,"This route request is already superseded.",cmd.Quality));return;}
        if(trip.Departure!=null&&!reserved)
        {Reply(false,"Another departure is already being confirmed.");return;}
        // Recover an accepted leg if its reply was interrupted after publish.
        if(trip.Id==cmd.Trip&&trip.Navigator==id&&trip.NavigationRequest==cmd.Item)
        {Reply(true);return;}
        if(cmd.Day!=Game1.Date.TotalDays||trip.Id!=cmd.Trip||!trip.Includes(id)||cmd.Count!=trip.Leg
            ||!reserved&&cmd.Quality<=trip.JoinSequence.GetValueOrDefault(id))
        {Reply(false,"The route changed. Check the chart again.");return;}
        if(!Built||f.currentLocation is not {} map||(!Aboard(map.Name)&&(trip.Area>=0||!AtPier(f))))
        {Reply(false,"You must be at the boat to set course.");return;}
        RefreshConstructionUnlock();
        if(Captain(trip)!=id||cmd.Arg<0||cmd.Arg>=Sea.Areas.Length||cmd.Arg==trip.Area||!RouteUnlocked(cmd.Arg))
        {Reply(false,"That course is unavailable.");return;}
        if(Game1.getOnlineFarmers().Any(p=>trip.Includes(p.UniqueMultiplayerID)&&p.UsingTool))
        {Reply(false,"Wait for everyone to reel in.");return;}
        if(trip.Area<0&&!finalizeDeparture&&DepartureBlocker(trip) is {} blocker)
        {Reply(false,"Wait for "+blocker+" to finish their menu or action at the pier.");return;}
        if(finalizeDeparture&&!AllCrewAboard(trip))
        {Reply(false,"The crew changed before boarding completed.");return;}
        int cost=routes.Cost(trip.Area,cmd.Arg,Shared("part0")=="1");
        PreserveLegacyFare(trip);
        var prior=PendingFare(id);
        if(prior!=null&&!FarePaid(f,prior)){Reply(false,"Wait for your previous voyage fare to settle.");return;}
        if(f.Stamina<=cost){Reply(false,"Too tired to sail.");return;}
        if(trip.Area<0)
        {
            if(!AllCrewAboard(trip))
            {
                // Reserve this exact order, but do not change the area or
                // charge passage until every current sailor is physically aboard.
                trip.Departure=new(cmd,id,trip.Crew.ToList());
                portDepartureDeadline.Value=Environment.TickCount64+PortDepartureGraceMs;
                Publish(trip);
                return;
            }
            MarkParticipants(trip);
            ArmArrival(trip,trip.Crew);
            trip.Departure=null;
            portDepartureDeadline.Value=0;
        }
        trip.Leg++;
        trip.Navigator=id;
        trip.NavigationRequest=cmd.Item;
        trip.Energy=cost;
        trip.Region=cmd.Arg;
        data[FareKey+id]=JsonSerializer.Serialize(new Fare(trip.Id+"/"+trip.Leg,cost));
        Publish(trip);
        Reply(true);
        if(f==Game1.player){PayPassage();if(Aboard(map.Name))Active.Value?.SyncSite(cmd.Arg);}
    }

    private static void Settle(Expedition trip)
    {
        var host=Game1.MasterPlayer;
        if(!Context.IsMainPlayer||trip.Id==""||Trip.Id!=trip.Id)return;
        trip.Days=Math.Max(1,Game1.Date.TotalDays-trip.Started+1);
        trip.Separate=host.useSeparateWallets;
        MarkParticipants(trip);
        var participants=trip.Participants.ToHashSet();
        var farmers=Game1.getAllFarmers().Where(p=>participants.Contains(p.UniqueMultiplayerID)).ToArray();
        // The completed report retains everyone who sailed, not just the
        // final connected roster. Cargo owners who left still get their share.
        trip.Crew=trip.Participants.ToList();
        trip.Embarking.Clear();
        trip.Resuming.Clear();
        var report=JsonSerializer.Serialize(trip);
        if(!trip.Separate)host.Money+=trip.Cargo.Sum(l=>l.Price*l.Count);
        foreach(var p in farmers)
        {
            if(trip.Separate)
            {
                int gold=trip.Cargo.Where(l=>l.Owner==p.UniqueMultiplayerID).Sum(l=>l.Price*l.Count);
                if(p==host)p.Money+=gold;
                else host.team.AddIndividualMoney(p,gold);
            }
            host.modData[Receipt+p.UniqueMultiplayerID]=report;
        }
        ResetVoyageAtPort();
        arrivalDeadlines.Value.Clear();
        awaitingReconnect.Value.Clear();
    }
}
