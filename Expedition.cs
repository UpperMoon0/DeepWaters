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
    // Distinguishes a real saved docked lobby from the previous version's
    // shore-side registrations. Never teleport a legacy waiting sailor aboard.
    public bool PortLobby {get;set;}
    public Dictionary<long,int> JoinSequence {get;set;}=new();
    public Dictionary<long,int> SeatSequence {get;set;}=new();
    public int Started {get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    internal int NightsAtSea=>Area<0?0:Math.Max(0,Game1.Date.TotalDays-Started);
    internal int PassageCost(int destination)=>Sea.PassageCost(Area,destination,ModEntry.Shared("part0")=="1",NightsAtSea);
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
    public Course? Course {get;set;}
    public int? TrawlDay {get;set;}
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
    private static readonly PerScreen<string> activeTripId=new(()=>"");
    private static readonly PerScreen<string> departureNotice=new(()=>"");
    private static readonly PerScreen<Dictionary<long,long>> arrivalDeadlines=new(()=>new());
    private static readonly PerScreen<HashSet<long>> awaitingReconnect=new(()=>new());
    // Network/warping and save-load handoffs are asynchronous. Give an
    // explicitly authorized embarkation a bounded time to reach the deck.
    private const long ArrivalGraceMs=30000;
    internal static bool Aboard(string name)=>name==Boat||name==Cabin;
    internal static bool OnShip(Farmer farmer)=>Trip.Includes(farmer.UniqueMultiplayerID)
        &&farmer.currentLocation is {} map&&Aboard(map.Name);
    internal static bool AtSea(Farmer farmer)=>Trip.Area>=0&&OnShip(farmer);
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
        var sailors=trip.Area>=0?trip.Crew:trip.Crew.Where(id=>Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==id&&OnShip(f)));
        foreach(long id in sailors.Concat(trip.Cargo.Select(l=>l.Owner)))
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
        if(!Context.IsMainPlayer||Trip.Id=="")return;
        var trip=Trip;
        CancelCourse(trip,"Choose a new route after waking.");
        if(trip.Area<0)
        {
            if(!trip.PortLobby)
            {
                if(trip.Cargo.Count>0)Settle(trip);
                else ResetVoyageAtPort();
                return;
            }
            // Only seats that reached the deck are eligible for a saved-port
            // resume. A pending shore boarding request is not a cabin stay.
            foreach(long id in trip.Embarking.Except(trip.Resuming).ToArray())
            {
                trip.Crew.Remove(id);trip.SeatSequence.Remove(id);
            }
            if(trip.Crew.Count==0)
            {
                if(trip.Cargo.Count>0)Settle(trip);
                else ResetVoyageAtPort();
                return;
            }
        }
        else MarkParticipants(trip);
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
                    if(location!=null&&Aboard(location))
                    {
                        if(location!=Cabin&&trip.Resuming.Contains(id)&&WaitingForArrival(id))continue;
                        if(trip.Resuming.Remove(id))changed=true;
                        if(trip.Embarking.Remove(id))changed=true;
                        arrivalDeadlines.Value.Remove(id);
                        continue;
                    }
                    if(trip.Embarking.Contains(id)&&WaitingForArrival(id)
                        &&(trip.Resuming.Contains(id)||location==null||AtPier(farmer)))continue;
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
        CancelCourse(Trip,"Departure cancelled; no sailors remain.");
        CancelPortDeparture("Departure cancelled; no sailors remain.");
        Publish(new(){PortEpoch=Guid.NewGuid().ToString("N"),PortLobby=true});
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
        =>(trip.Course==null||shownCourse.Value==trip.Course.Token)&&OnShip(Game1.player)&&!trip.Resuming.Contains(Game1.player.UniqueMultiplayerID)&&!Game1.player.UsingTool&&!Game1.fadeToBlack&&!Game1.eventUp
            &&Game1.locationRequest==null&&Game1.player.timeWentToBed.Value==0&&!TransferPending;

    private static void AdvertiseDepartureReadiness()
    {
        var data=Game1.player.modData;
        var trip=Trip;
        if(LocallyReady(trip))
        {
            string ready=trip.Course?.Token??trip.Id;
            if(!data.TryGetValue(ReadyKey,out var previous)||previous!=ready)data[ReadyKey]=ready;
        }
        else data.Remove(ReadyKey);
    }

    private static string? DepartureBlocker(Expedition trip,long? awaitingSync=null)
    {
        var online=Game1.getOnlineFarmers().ToDictionary(f=>f.UniqueMultiplayerID);
        foreach(long id in trip.Crew)
        {
            // Pending shore admissions are not passengers. A crossing does
            // not drag them along or wait for an abandoned boarding request.
            if(id==awaitingSync||!online.TryGetValue(id,out var f)||!OnShip(f))continue;
            bool ready=!f.UsingTool&&f.timeWentToBed.Value==0&&!f.modData.ContainsKey(Outbox)
                &&(f==Game1.player?LocallyReady(trip):f.modData.TryGetValue(ReadyKey,out var token)&&token==(trip.Course?.Token??trip.Id));
            if(!ready)return f.Name;
        }
        return null;
    }

    internal static void Send(string action,int arg=0,string item="",int quality=0,int count=0)
    {
        if(action=="return"){Dispatch(CreateReturnOrder());return;}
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

    internal static Order CreateReturnOrder()=>CreateSailOrder(-1,Guid.NewGuid().ToString("N")) with {Action="return"};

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
    private void InstallCrew()
    {
        InstallHelm();
        Helper.Events.Multiplayer.ModMessageReceived+=(_,e)=>{
            if(e.FromModID!=ModManifest.UniqueID||!Context.IsWorldReady)return;
            if(e.Type=="crew"&&Context.IsMainPlayer&&Game1.getOnlineFarmers().FirstOrDefault(f=>f.UniqueMultiplayerID==e.FromPlayerID) is {} who)
                Execute(who,e.ReadAs<Order>());
            if(e.Type=="notice"&&e.FromPlayerID==Game1.MasterPlayer.UniqueMultiplayerID)
                Game1.addHUDMessage(new HUDMessage(e.ReadAs<string>(),2));
        };
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            resume.Value=false;pendingReceiptAck.Value="";arrivedTrip.Value="";activeTripId.Value="";departureNotice.Value="";arrivalDeadlines.Value.Clear();awaitingReconnect.Value.Clear();
            rawTrip.Value="";snapshot.Value=new();
        };
        Helper.Events.GameLoop.SaveLoaded+=(_,_)=>{resume.Value=true;arrivedTrip.Value="";EnsurePortEpoch();PrepareResume();};
        Helper.Events.GameLoop.DayEnding+=(_,_)=>{if(Context.IsMainPlayer){CancelCourse(Trip,"Departure cancelled for the night.");ReconcileCrew();}};
        Helper.Events.GameLoop.DayStarted+=(_,_)=>{Voyage.LivewellMorning();Active.Value=null;activeTripId.Value="";resume.Value=true;arrivedTrip.Value="";EnsurePortEpoch();PrepareResume();};
        Helper.Events.GameLoop.UpdateTicked+=(_,e)=>{
            if(!Context.IsWorldReady||Game1.MasterPlayer==null||Game1.player==null)return;
            AdvertiseDepartureReadiness();
            bool localTransition=Game1.currentLocation==null||Game1.locationRequest!=null||Game1.fadeToBlack||Game1.eventUp;
            // Settle host-owned membership independently of the host's local
            // dialogue/event/fade. When stable, process transfers FIRST so
            // genuinely accepted cargo is included in the final settlement.
            if(!localTransition)SyncTransfers();
            if(Context.IsMainPlayer){EnsurePortEpoch();PreserveLegacyFare(Trip);ReconcileCrew();ProgressPortDeparture();ProgressCourse();}
            if(localTransition||Game1.currentLocation==null)return;
            PayPassage();
            Active.Value?.UpdateSailingRequest();
            var player=Game1.player;
            long id=player.UniqueMultiplayerID;
            var trip=Trip;
            bool aboard=Aboard(Game1.currentLocation.Name);
            if(trip.Includes(id))
            {
                if(trip.Area<0&&trip.Resuming.Contains(id)&&trip.Embarking.Contains(id)&&Game1.currentLocation.Name!=Cabin)
                {
                    if(Context.IsPlayerFree&&!player.UsingTool)Game1.warpFarmer(Cabin,4,8,1);
                    return;
                }
                if(trip.Area<0&&!aboard)
                {
                    // Admission is for this gangway only. Leaving the pier or a
                    // completed walk-off never teleports the farmer back aboard.
                    if(trip.Embarking.Contains(id)&&arrivedTrip.Value!=trip.Id&&AtPier(player)
                        &&Context.IsPlayerFree&&!player.UsingTool)
                    {
                        Game1.warpFarmer(Boat,19,18,1);
                    }
                    else if(e.IsMultipleOf(30))Send("cancelBoarding");
                    return;
                }
                bool resuming=trip.Area>=0&&trip.Resuming.Contains(id)&&trip.Embarking.Contains(id)
                    &&Game1.currentLocation.Name!=Cabin;
                if(aboard&&!resuming)arrivedTrip.Value=trip.Id;
                bool joining=resuming;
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
                if(Active.Value==null||activeTripId.Value!=trip.Id)
                {
                    if(Game1.activeClickableMenu==Active.Value&&Active.Value!=null)Game1.exitActiveMenu();
                    if(!Context.IsPlayerFree)return;
                    Active.Value=new Voyage(api,Helper);
                    activeTripId.Value=trip.Id;
                }
                // A return leaves the same people on the same deck/cabin. The
                // new port residency gets its own fresh trip and report.
                if(trip.Area<0&&aboard)
                {
                    ProcessReceipts(e.IsMultipleOf(30),e.IsMultipleOf(10));
                    return;
                }
                if(joining&&!player.UsingTool&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value))
                {
                    if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                    Game1.warpFarmer(Cabin,4,8,1);
                    // Sync the destination after the actual warp completes.
                    return;
                }
                if(aboard||trip.Area<0)Active.Value.SyncSite(trip.Area);
                resume.Value=false;
                return;
            }
            resume.Value=false;arrivedTrip.Value="";activeTripId.Value="";departureNotice.Value="";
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
    // stack on receipt, including the host's own requests.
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
        if(cmd.Action is "sail" or "return"){ExecuteSail(f,cmd);return;}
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
            if(trip.Departure!=null||trip.Course!=null){Notice(f,"Departure underway. Wait for the Tidefin to return.");return;}
            if(data.ContainsKey(Receipt+id)){Notice(f,"Close your last trip report first.");return;}
            if(trip.Crew.Count==0)trip=new(){PortEpoch=trip.PortEpoch,PortLobby=true,JoinSequence=trip.JoinSequence,Region=-1,Id=Guid.NewGuid().ToString("N"),Started=Game1.Date.TotalDays};
            trip.Crew.Add(id);
            trip.SeatSequence[id]=cmd.Quality;
            trip.Embarking.Add(id);
            arrivalDeadlines.Value[id]=Environment.TickCount64+ArrivalGraceMs;
            Publish(trip);
            return;
        }
        if(trip.Id!=cmd.Trip||!trip.Includes(id))return;
        // A passenger may have reconnected at home or the berth may now be
        // obstructed. They can still relinquish their own unlaunched seat.
        if(cmd.Action=="cancelBoarding")
        {
            // A delayed cancellation must not remove a later seat in the same port residency.
            if(trip.Area>=0||cmd.Quality!=trip.SeatSequence.GetValueOrDefault(id)||OnShip(f)||trip.Resuming.Contains(id))return;
            trip.Crew.Remove(id);
            trip.SeatSequence.Remove(id);
            trip.Embarking.Remove(id);
            trip.Resuming.Remove(id);
            arrivalDeadlines.Value.Remove(id);
            if(trip.Crew.Count==0)
            {
                if(trip.Cargo.Count>0)Settle(trip);
                else ResetVoyageAtPort();
            }
            else Publish(trip);
            return;
        }
        if(!OnShip(f))return;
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
            case "agree":
            case "veto":
                RespondToCourse(f,cmd);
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
        Publish(trip);
    }

    private static void ProgressPortDeparture()
    {
        // Old versions could save a pending staged departure. Do not carry
        // an old shore-side reservation into the physical lobby.
        if(Trip.Departure!=null)CancelPortDeparture("The boarding model changed; set course from the docked ship.");
    }

    private void ExecuteSail(Farmer f,Order cmd,bool confirmed=false)
    {
        long id=f.UniqueMultiplayerID;
        var data=Game1.MasterPlayer.modData;
        var trip=Trip;
        if(!Guid.TryParseExact(cmd.Item,"N",out _)||cmd.Quality<=0)return;
        var history=ReadSailHistory(id);
        void Reply(bool accepted,string reason="")
        {
            RecordSailReply(id,cmd,accepted,reason);
            if(!accepted&&cmd.Action=="return")Notice(f,reason);
        }
        // A rejected request cannot become accepted later when its blocker
        // clears, even if newer replies overwrite the outbound response.
        if(history.Recent.FirstOrDefault(r=>r.Token==cmd.Item) is {} previous)
        {PublishSailReply(id,previous);return;}
        if(trip.Course is {} existing)
        {
            if(existing.Sailor==id&&existing.Request.Item==cmd.Item)return; // same network retry
            Reply(false,"Another crossing is pending.");return;
        }
        if(!confirmed&&cmd.Quality<=history.Highest)
        {PublishSailReply(id,new SailReply(cmd.Item,false,"This route request is already superseded.",cmd.Quality));return;}
        if(trip.Departure!=null)
        {Reply(false,"Wait for an old boarding reservation to clear.");return;}
        // Recover an accepted leg if its reply was interrupted after publish.
        if(trip.Id==cmd.Trip&&trip.Navigator==id&&trip.NavigationRequest==cmd.Item)
        {Reply(true);return;}
        if(cmd.Day!=Game1.Date.TotalDays||trip.Id!=cmd.Trip||!trip.Includes(id)||cmd.Count!=trip.Leg
            ||cmd.Quality<=trip.JoinSequence.GetValueOrDefault(id))
        {Reply(false,"The route changed. Check the chart again.");return;}
        if(!Built||!OnShip(f)||f.currentLocation is not {} map)
        {Reply(false,"You must be at the boat to set course.");return;}
        RefreshConstructionUnlock();
        bool home=cmd.Action=="return";
        if(home?trip.Area<0:cmd.Arg<0||cmd.Arg>=Sea.Areas.Length||cmd.Arg==trip.Area||!RouteUnlocked(cmd.Arg))
        {Reply(false,"That course is unavailable.");return;}
        if(Game1.getOnlineFarmers().Any(p=>OnShip(p)&&p.UsingTool))
        {Reply(false,"Wait for everyone to reel in.");return;}
        if(trip.Area<0&&Game1.getOnlineFarmers().Any(p=>OnShip(p)&&data.ContainsKey(Receipt+p.UniqueMultiplayerID)))
        {Reply(false,"Close the previous voyage reports before sailing.");return;}
        var crew=Occupants();
        // The initiating screen can clear a cargo outbox before its net
        // field reaches the host. Only defer the remote initiator's check,
        // and only for proposals: commit still requires every fresh token.
        long? awaitingSync=crew.Count>1&&f!=Game1.player?id:null;
        if(!confirmed&&DepartureBlocker(trip,awaitingSync) is {} blocker)
        {Reply(false,"Wait for "+blocker+" to step aboard and finish their action.");return;}
        int cost=home?0:trip.PassageCost(cmd.Arg);
        if(!home)
        {
            PreserveLegacyFare(trip);
            var prior=PendingFare(id);
            if(prior!=null&&!FarePaid(f,prior)){Reply(false,"Wait for your previous voyage fare to settle.");return;}
            if(f.Stamina<=cost){Reply(false,Sea.Tired(cost,trip.Area>=0));return;}
        }
        if(!confirmed&&crew.Count>1){ProposeCourse(trip,id,cmd,crew);return;}
        if(home){Settle(trip,true);Reply(true);return;}
        if(trip.Area<0)
        {
            var aboard=crew.ToHashSet();
            foreach(long pending in trip.Crew.Where(member=>!aboard.Contains(member)).ToArray())
            {
                trip.Crew.Remove(pending);trip.SeatSequence.Remove(pending);
            }
            if(trip.Crew.Count==0||!AllCrewAboard(trip)){Reply(false,"No ready crew are physically aboard.");return;}
            // Sleeping in the port lobby is not a night at sea.
            trip.Started=Game1.Date.TotalDays;
            MarkParticipants(trip);
            trip.Embarking.Clear();
            trip.Resuming.Clear();
            arrivalDeadlines.Value.Clear();
            awaitingReconnect.Value.Clear();
        }
        trip.Leg++;
        trip.Navigator=id;
        trip.NavigationRequest=cmd.Item;
        trip.Energy=cost;
        trip.Region=cmd.Arg;
        // Reserve the net once per ship/region/day, across voyages and
        // changes of driver. Only the accepted navigator collects it.
        trip.TrawlDay=null;
        string net=Sea.Key+"shipNet/"+cmd.Arg;
        int today=Game1.Date.TotalDays;
        if(Shared("part4")=="1"&&(!data.TryGetValue(net,out var used)||used!=today.ToString()))
        {
            data[net]=today.ToString();
            trip.TrawlDay=today;
        }
        data[FareKey+id]=JsonSerializer.Serialize(new Fare(trip.Id+"/"+trip.Leg,cost));
        Publish(trip);
        Reply(true);
        if(f==Game1.player){PayPassage();if(Aboard(map.Name))Active.Value?.SyncSite(cmd.Arg);}
    }

    private static void Settle(Expedition trip,bool keepDocked=false)
    {
        var host=Game1.MasterPlayer;
        if(!Context.IsMainPlayer||trip.Id==""||Trip.Id!=trip.Id)return;
        CancelCourse(trip,"The voyage ended.");
        var dockedCrew=keepDocked?trip.Crew.Where(id=>Game1.getOnlineFarmers().Any(p=>p.UniqueMultiplayerID==id&&OnShip(p))).ToList():new List<long>();
        var seats=trip.SeatSequence.Where(kv=>dockedCrew.Contains(kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value);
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
        if(dockedCrew.Count==0)ResetVoyageAtPort();
        else Publish(new Expedition{Id=Guid.NewGuid().ToString("N"),PortEpoch=Guid.NewGuid().ToString("N"),PortLobby=true,Region=-1,
            Started=Game1.Date.TotalDays,Crew=dockedCrew,SeatSequence=seats,JoinSequence=new(seats)});
        arrivalDeadlines.Value.Clear();
        awaitingReconnect.Value.Clear();
    }
}
