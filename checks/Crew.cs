using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;
using StardewModdingAPI;
using StardewValley.Tools;
namespace DeepWaters;
public sealed partial class ModEntry
{
    private void CheckCrew()
    {
        var root=Helper.DirectoryPath;
        var file=Path.Combine(root,"result.txt");
        void Log(string s)=>File.AppendAllText(file,$"\n{Context.ScreenId} {s}");
        int tick=0;
        bool boot=false,started=false,selected=false;
        int[] stage=new int[2],cash=new int[2];
        int guestTrawlValue=0;
        int[] filled=Array.Empty<int>();
        bool seenDeck=false,seenCargo=false,guestAtDockBin=false;
        int[] buildPhase=new int[2];
        int houseCash=0,refitTest=0,refitCash=0;
        long[] crewIds=new long[2];
        bool rejoined=false,postTickRegistered=false,hostEventFixture=false,hostEventPrevious=false,busyReturnObserved=false;
        int settledTick=0,rosterTick=0;
        string completedTrip="",remoteCourseToken="",staleCourseToken="";
        int remoteCourseLeg=0,dockedDay=0;
        Order? blockedCourseA=null;
        var crewTracks=new SchoolTrack?[2];
        float passengerEnergy=0,hostEnergy=0;
        long firstCountdown=0;
        string cancelled="",returningTrip="";
        Order? retry=null;
        SailReply? blockedReplyA=null;
        Helper.Events.Display.RenderedActiveMenu+=(_,e)=>{
            if(Context.ScreenId!=0||stage[0] is not (16 or 17))return;
            var batch=e.SpriteBatch;
            batch.End();
            batch.Begin(Microsoft.Xna.Framework.Graphics.SpriteSortMode.Deferred,Microsoft.Xna.Framework.Graphics.BlendState.AlphaBlend,Microsoft.Xna.Framework.Graphics.SamplerState.PointClamp);
            var target=(Microsoft.Xna.Framework.Graphics.RenderTarget2D)batch.GraphicsDevice.GetRenderTargets()[0].RenderTarget;
            using var output=File.Create(Path.Combine(root,stage[0]==16?"Crew.png":"Manifest.png"));
            target.SaveAsPng(output,target.Width,target.Height);
            if(stage[0]==16)seenDeck=true;else seenCargo=true;
        };
        Helper.Events.GameLoop.UpdateTicked+=(_,e)=>{
        try{
            int i=Context.ScreenId==0?0:1;
            if(i==0&&!postTickRegistered)
            {
                // Register after Entry, so this executes after the production
                // UpdateTicked handler. Only the real mod callback sees the
                // simulated host-local event gate; vanilla never receives
                // a fake event object or altered next-frame state.
                postTickRegistered=true;
                Helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
                    if(Context.ScreenId!=0||!hostEventFixture)return;
                    if(Trip.Id=="")busyReturnObserved=true;
                    Game1.eventUp=hostEventPrevious;hostEventFixture=false;
                };
            }
            if(i==0&&stage[0]==28&&stage[1]==29&&Trip.Id!="")
            {
                hostEventPrevious=Game1.eventUp;
                Game1.eventUp=true;hostEventFixture=true;
            }
            if(i==0&&++tick>13000){Log("FAIL Timeout");Game1.game1.Exit();return;}
            if(i==0&&!boot&&tick>125&&Game1.activeClickableMenu is TitleMenu)
            {
                boot=true;
                Game1.startingCabins=1;
                Game1.game1.loadForNewGame(false);
                Game1.saveOnNewDay=false;
                Game1.player.currentLocation=Utility.getHomeOfFarmer(Game1.player);
                Game1.player.Position=new Vector2(9,9)*64;
                Game1.player.isInBed.Value=true;
                Game1.player.Name="Skipper";Game1.player.farmName.Value="Pilot";
                Game1.player.eventsSeen.Add("60367");
                Game1.NewDay(0);Game1.exitActiveMenu();Game1.setGameMode(3);
            }
            if(!boot)return;
            if(e.IsMultipleOf(120))Log($"stage={stage[i]} course={(Context.IsWorldReady?Trip.Course?.Seconds:null)} mode={Game1.gameMode} menu={Game1.activeClickableMenu} free={Context.IsPlayerFree} map={Game1.currentLocation?.Name} cargo={(Context.IsWorldReady?Trip.Cargo.Count:-1)} item={Game1.player?.Items.ElementAtOrDefault(1)?.DisplayName}");
            if(i>0&&Game1.activeClickableMenu is FarmhandMenu fm&&!selected)
            {
                var slots=Helper.Reflection.GetField<List<LoadGameMenu.MenuSlot>>(fm,"menuSlots").GetValue();
                if(slots.Count>0&&slots[0] is FarmhandMenu.FarmhandSlot slot){
                    slot.Farmer.Name="Mate";slot.Farmer.isCustomized.Value=true;
                    Log("select");selected=true;slot.Activate();
                }
            }
            if(stage[i] is 7 or 56&&e.IsMultipleOf(60)&&Game1.activeClickableMenu is LevelUpMenu or DialogueBox)
                Game1.activeClickableMenu.exitThisMenu();
            if(!Context.IsWorldReady||Game1.currentLocation==null||Game1.player==null||Game1.fadeToBlack||Game1.locationRequest!=null||tick<280)return;
            Game1.saveOnNewDay=false;
            if(i==0&&!started)
            {
                var farm=Game1.getFarm();
                if(!Game1.game1.IsLocalCoopJoinable()){
                    farm.buildStructure("Cabin",new Vector2(40,20),Game1.player,out var building,true,true);
                    if(building!=null)building.daysOfConstructionLeft.Value=0;
                }
                Log("joinable "+Game1.game1.IsLocalCoopJoinable());
                if(ConstructionUnlocked)throw new Exception("Premature farm unlock");
                Game1.player.useSeparateWallets=true;started=true;
                GameRunner.instance.AddGameInstance(PlayerIndex.Two);return;
            }
            var p=Game1.player;
            if(i==1&&Game1.activeClickableMenu is CharacterCustomization){p.Name="Mate";p.isCustomized.Value=true;Game1.exitActiveMenu();}
            if(stage[i]==0&&Context.IsPlayerFree)
            {
                p.fishingLevel.Value=i==1?10:0;p.experiencePoints[1]=i==1?31500:0;p.Items[0]=null;
                p.Items[1]=ItemRegistry.Create("(O)"+Sea.Id(0),i+1,2);
                Game1.warpFarmer("Beach",43,35,1);stage[i]++;return;
            }
            // Real host/farmhand menu and owner-side transfer on the disposable
            // split-screen farm. Farmhand unlocks the shipyard; host and
            // farmhand both supply materials even at Fishing 0.
            if(stage[i]==1&&buildPhase[i]!=4&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree)
            {
                void Donate()
                {
                    UsePier();
                    if(Game1.activeClickableMenu is not BuildMenu menu)throw new Exception("Missing shared shipyard");
                    menu.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
                    menu.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.A);
                }
                if(!ConstructionUnlocked)return;
                if(Context.IsMainPlayer!=(i==0)||(p.UniqueMultiplayerID==Game1.MasterPlayer.UniqueMultiplayerID)!=(i==0))
                    throw new Exception("Expected distinct host and farmhand identities");
                if(i==0&&buildPhase[i]==0)
                {
                    if(Level(p)!=0)throw new Exception("Host unexpectedly qualified");
                    p.Items[2]=ItemRegistry.Create("(O)388",42);
                    Donate();
                    if(ReadBuild("parts/0/(O)388")!=42||p.Items.CountId("(O)388")!=0)throw new Exception("Unqualified host delivery");
                    if(DeliverParts(p,"v2:400,0,0")||ReadBuild("parts/0/(O)388")!=42||Pending)
                        throw new Exception("Stale overlapping offer changed construction");
                    if(DeliverParts(p,"0,0,0")||DeliverParts(p,"v2:0,0,0"))
                        throw new Exception("Legacy/empty donation accepted");
                    buildPhase[0]=1;return;
                }
                if(i==1&&buildPhase[i]==0&&ReadBuild("parts/0/(O)388")==42)
                {
                    if(FarmRank<13)throw new Exception("Qualifying farmhand's route unlock was not shared");
                    p.fishingLevel.Value=0;p.experiencePoints[1]=0;
                    p.Items[2]=ItemRegistry.Create("(O)388",358);
                    p.Items[3]=ItemRegistry.Create("(O)709",150);
                    p.Items[4]=ItemRegistry.Create("(O)335",15);
                    Donate();buildPhase[1]=1;return;
                }
                if(i==1&&buildPhase[i]==1&&Pending&&!TransferPending)
                {
                    if(p.Items.CountId("(O)388")+p.Items.CountId("(O)709")+p.Items.CountId("(O)335")!=0)
                        throw new Exception("Remote partial delivery debit");
                    buildPhase[1]=2;return;
                }
                if(i==0&&buildPhase[i]==1&&buildPhase[1]==2)
                {
                    if(!Pending||!ConstructionUnlocked||!Game1.MasterPlayer.modData.ContainsKey(BuildUnlockKey))
                        throw new Exception("Shared unlock was not persisted");
                    for(int n=1;n<=2;n++)
                    {
                        if(Stage!=0||DeliveryStage!=n)throw new Exception("Incorrect shared stage");
                        foreach(var part in Steps[n].Parts)p.addItemToInventoryBool(ItemRegistry.Create(part.Id,part.Count));
                        Donate();if(!Pending)throw new Exception("Shared stage delivery");
                        if(ReadBuild("due")!=Game1.Date.TotalDays+3)throw new Exception("Prepayment changed hull deadline");
                    }
                    // First use the separate wallet for a partial gold payment.
                    buildPhase[0]=2;return;
                }
                if(i==1&&buildPhase[i]==2&&DeliveryStage==3)
                {
                    p.Money=10000;Donate();buildPhase[1]=3;return;
                }
                if(i==1&&buildPhase[i]==3&&ReadBuild("parts/3/g")==10000&&!TransferPending)
                {
                    if(p.Money!=0)throw new Exception("Separate wallet was not charged once");
                    buildPhase[i]=5;return;
                }
                if(i==0&&buildPhase[i]==2&&buildPhase[1]==5)
                {
                    p.useSeparateWallets=false;p.Money=95000;
                    houseCash=p.Money;buildPhase[0]=3;return;
                }
                if(i==1&&buildPhase[i]==5&&!p.useSeparateWallets&&p.Money==95000)
                {
                    Donate();buildPhase[1]=6;return;
                }
                if(i==1&&buildPhase[i]==6&&Pending&&!TransferPending)
                {
                    if(p.Money!=5000)throw new Exception("Remote shared wallet was not charged once");
                    // Legacy boat-use evidence belongs only to the farmhand.
                    p.modData[Sea.Key+"seen-migration-fixture"]="1";
                    buildPhase[1]=4;return;
                }
                if(i==0&&buildPhase[i]==3&&buildPhase[1]==4)
                {
                    if(!Pending||p.Money!=houseCash-90000)throw new Exception("Shared wallet payment");
                    if(!Game1.getAllFarmers().Any(f=>f!=p&&f.modData.ContainsKey(Sea.Key+"seen-migration-fixture")))return;
                    if(LaunchDay()!=Game1.Date.TotalDays+10)throw new Exception("Missing launch forecast");
                    AdvanceBuild(Game1.Date.TotalDays+9);
                    if(Built||Stage!=3||CanFund(3))throw new Exception("Early launch or duplicate charge");
                    AdvanceBuild(Game1.Date.TotalDays+10);
                    if(!Built||!ConstructionUnlocked)throw new Exception("Completed farm boat lost visibility");
                    // Reproduce loading a legacy save where only the remote
                    // farmer has boat-use evidence. The host has no built key.
                    Game1.MasterPlayer.modData.Remove(BuiltKey);
                    MigrateBoat();
                    if(!Built)throw new Exception("Legacy farmhand boat was not migrated");
                    if(FarmRank<13||!RouteUnlocked(1)||RouteUnlocked(2))throw new Exception("Persisted farm route gates");
                    p.useSeparateWallets=true;
                    buildPhase[0]=4;Log("mixed-level construction and both wallets OK");
                }
                return;
            }
            if(stage[i]==1&&Built&&buildPhase.All(phase=>phase==4)&&i==1)
                p.modData.Remove(Sea.Key+"seen-migration-fixture");
            if(stage[i]==1&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree&&Built)
            {
                if(i==0&&stage[1]!=21)return;
                p.setTileLocation(BoardingTile.ToVector2());p.faceDirection(1);p.SetMovingRight(true);
                p.movementDirections.Clear();p.movementDirections.Add(1);
                Log($"walk in tile={p.TilePoint} moving={p.isMoving()} facing={p.FacingDirection} pier={AtPier(p)} free={Context.IsPlayerFree}");
                TryWalkGangway();
                stage[i]=i==1?20:2;return;
            }
            if(stage[i]==20&&Active.Value!=null)
            {
                if(Game1.currentLocation.Name!=Boat||Game1.activeClickableMenu!=null)throw new Exception("Physical walk-on did not board");
                p.setTileLocation(DeckGangway.ToVector2());p.faceDirection(3);p.SetMovingLeft(true);
                p.movementDirections.Clear();p.movementDirections.Add(3);TryWalkGangway();
                stage[i]=21;return;
            }
            if(stage[i]==21&&Game1.currentLocation.Name=="Beach"&&!Trip.Includes(p.UniqueMultiplayerID)&&Trip.Crew.Count==1)
            {
                Log("walking west disembarked and released the port seat");Game1.warpFarmer("Beach",43,35,1);stage[i]=22;return;
            }
            if(stage[i]==22&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree&&Built)
            {Log("boarding "+p.UniqueMultiplayerID);UsePier();stage[i]=2;return;}
            if(i==0&&stage[1]==52)
                guestAtDockBin=Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==crewIds[1]&&CanUseShipBin(f));
            if(stage[i]==2&&Active.Value!=null&&stage[1]!=21&&stage[1]!=22&&Trip.Crew.Count==2)
            {
                crewIds[i]=p.UniqueMultiplayerID;
                if(Level(p)!=0||p.Items.Any(it=>it is FishingRod)||!Trip.Includes(p.UniqueMultiplayerID))
                    throw new Exception("Expected rodless novice in crew");
                if(Game1.currentLocation.Name!=Boat||Game1.activeClickableMenu!=null||!OnShip(p))
                    throw new Exception("Walk aboard must leave the novice on a usable deck without a menu");
                if(refitTest<3)
                {
                    var part=Sea.Parts[1];
                    if(i==1&&refitTest==0)
                    {
                        refitCash=p.Money;p.Money=part.Cost;
                        foreach(var m in part.Materials)p.addItemToInventoryBool(ItemRegistry.Create(m.Key,m.Count));
                        Send("buy",1,count:Trip.Leg);
                        if(!TransferPending)throw new Exception("No owner refit ticket");
                        refitTest=1;
                    }
                    else if(i==1&&refitTest==1&&!TransferPending)
                    {
                        if(Refit?.Part!=1||p.Money!=0||part.Materials.Any(m=>p.Items.CountId(m.Key)!=0))
                            throw new Exception("Remote refit debits");
                        p.Money=refitCash;refitTest=2;
                    }
                    else if(i==0&&refitTest==2)
                    {
                        var order=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                        Dispatch(order);
                        if(ReadSailReply(p.UniqueMultiplayerID)?.Reason!=YardHold||Refit==null||Trip.Area>=0)
                            throw new Exception("Crew left during work");
                        AdvanceRefit(Game1.Date.TotalDays+part.Nights);
                        if(Refit!=null||Shared("part1")!="1")throw new Exception("Remote refit did not finish");
                        refitTest=3;Log("Guest materials and money charged once; host departure held until ready");
                    }
                    return;
                }
                if(i==1)
                {
                    // A cabin occupant takes the crossing, even with the
                    // ship menu active. Mark a genuine in-flight tool action
                    // first to verify no region changes during fishing.
                    p.setTileLocation(new Vector2(19,18));
                    UseCabin();stage[1]=31;return;
                }
                if(stage[1]!=32||DepartureBlocker(Trip)==null)return;
                if(!OnShip(p)||!RouteUnlocked(0)||!RouteUnlocked(1)||RouteUnlocked(2))
                    throw new Exception("Shared route progression");
                blockedCourseA=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                Dispatch(blockedCourseA);
                blockedReplyA=ReadSailReply(p.UniqueMultiplayerID);
                if(blockedReplyA?.Token!=blockedCourseA.Item||blockedReplyA.Accepted||Trip.Area>=0)
                    throw new Exception("Blocked departure accepted");
                var blockedCourseB=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                Dispatch(blockedCourseB);
                if(ReadSailReply(p.UniqueMultiplayerID)?.Accepted!=false||Trip.Area>=0)
                    throw new Exception("Second blocked departure accepted");
                stage[0]=31;return;
            }
            if(i==1&&stage[i]==31&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {
                var bin=Bins(Game1.currentLocation).Single();
                p.setTileLocation(new Vector2(bin.X-1,bin.Y));
                Interact(bin);
                if(Game1.activeClickableMenu is not ShipBinMenu||!CanUseShipBin(p))
                    throw new Exception("Docked guest could not access ship bin");
                Game1.exitActiveMenu();
                // Exercise the real owner transfer while still docked and
                // withdraw again so later payout tests retain exact values.
                stage[1]=52;return;
            }
            if(i==1&&stage[i]==52&&guestAtDockBin)
            {
                var item=(StardewValley.Object)p.Items[1]!;
                Send("deposit",1,item.QualifiedItemId,item.Quality,item.Stack);
                stage[1]=50;return;
            }
            if(i==1&&stage[i]==50&&!TransferPending&&Trip.Cargo.Any(l=>l.Owner==p.UniqueMultiplayerID))
            {
                var lot=Trip.Cargo.Single(l=>l.Owner==p.UniqueMultiplayerID);
                // Both farmers are present. Settling here must not send the
                // guest's sale report to the host or replace an unread one.
                var dock=new Expedition{Id=Trip.Id,Region=-1,Crew=new(Trip.Crew),Cargo=new(Trip.Cargo)};
                MarkParticipants(dock);
                if(dock.Crew.Count!=2||!dock.Participants.SequenceEqual(new[]{p.UniqueMultiplayerID}))
                    throw new Exception("Dock visitor incorrectly included in sale");
                dock.Crew.Remove(p.UniqueMultiplayerID);
                MarkParticipants(dock);
                if(!dock.Participants.SequenceEqual(new[]{p.UniqueMultiplayerID}))
                    throw new Exception("Departed dock cargo owner lost");
                Send("withdraw",lot.Price,item:lot.Id,quality:lot.Quality,count:lot.Count);
                stage[1]=51;return;
            }
            if(i==1&&stage[i]==51&&!TransferPending&&!Trip.Cargo.Any(l=>l.Owner==p.UniqueMultiplayerID))
            {
                // Use the actual sleep prompt but cancel: docked beds work.
                if(p.Items.CountId("(O)"+Sea.Id(0))!=2)throw new Exception("Docked withdrawal lost fish");
                if(p.Items[1]==null)
                {
                    int slot=p.Items.ToList().FindIndex(it=>it?.ItemId==Sea.Id(0));
                    p.Items[1]=p.Items[slot];p.Items[slot]=null;
                }
                p.setTileLocation(new Vector2(Bunk.X,Bunk.Y+1));
                Interact(Bunk);
                if(Game1.activeClickableMenu is not DialogueBox)throw new Exception("Docked sleep prompt unavailable");
                AdvertiseDepartureReadiness();
                if(p.modData.ContainsKey(ReadyKey))throw new Exception("Departure ready during sleep prompt");
                Game1.exitActiveMenu();Game1.dialogueUp=false;p.isInBed.Value=false;p.CanMove=true;
                AdvertiseDepartureReadiness();
                if(!p.modData.TryGetValue(ReadyKey,out string? readyTrip)||readyTrip!=Trip.Id)
                    throw new Exception("Departure still blocked after cancelling sleep");
                CheckPortSound();
                Log("Docked cabin, bed prompt, Beach music and remote deposit/withdraw verified");
                p.UsingTool=true;stage[1]=32;return;
            }
            if(i==1&&stage[i]==32&&stage[0]==31)
            {
                p.UsingTool=false;
                passengerEnergy=p.Stamina;
                Active.Value!.OpenChart();stage[1]=53;return;
            }
            if(i==0&&stage[i]==31&&stage[1]==53&&DepartureBlocker(Trip)==null)
            {
                Dispatch(blockedCourseA!);
                if(Trip.Area>=0||ReadSailReply(p.UniqueMultiplayerID)!=blockedReplyA)
                    throw new Exception("Previously rejected command resurrected");
                for(int n=0;n<33;n++)Dispatch(CreateSailOrder(2,Guid.NewGuid().ToString("N")));
                var history=ReadSailHistory(p.UniqueMultiplayerID);
                int highest=history.Highest;
                if(history.Recent.Count!=32||history.Recent.Any(r=>r.Token==blockedCourseA!.Item))
                    throw new Exception("Sailing terminal history did not stay bounded");
                Dispatch(blockedCourseA!);
                if(Trip.Area>=0||ReadSailReply(p.UniqueMultiplayerID)?.Accepted!=false||ReadSailHistory(p.UniqueMultiplayerID).Highest!=highest)
                    throw new Exception("Evicted stale rejected order was re-admitted");
                var rod=new FishingRod(3);
                p.Items[0]=rod;p.CurrentToolIndex=0;
                if(BlockDockedFishing(rod,Game1.currentLocation,p))
                    throw new Exception("Legitimate docked cast blocked");
                p.UsingTool=true;
                rod.beginUsing(Game1.currentLocation,(int)p.Position.X,(int)p.Position.Y,p);
                if(!rod.isTimingCast)throw new Exception("Native docked cast was not started");
                rod.doneFishing(p,false);p.UsingTool=false;p.CanMove=true;
                var coastal=Game1.currentLocation.getFish(1000,null,3,p,0,new Vector2(28,20));
                if(coastal==null||coastal.ItemId.StartsWith(Sea.Id(0).Split('_')[0]+"_"))
                    throw new Exception("Docked waters returned an invalid offshore catch");
                p.Items[0]=null;
                Log("Native coastal cast and Beach fish selection verified");
                Send("sail",2);
                if(Trip.Area>=0)throw new Exception("Locked route accepted");
                Active.Value!.OpenChart();
                hostEnergy=p.Stamina;
                retry=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                Dispatch(retry);
                cancelled=Trip.Course?.Token??throw new Exception("No shared departure notice");
                Dispatch(retry);
                if(Trip.Area!=-1||Trip.Course?.Token!=cancelled)throw new Exception("Duplicate departure");
                stage[0]=61;return;
            }
            if(i==1&&stage[1]==53&&stage[0]==61&&Trip.Course is {Seconds:>0} proposal)
            {
                if(shownCourse.Value!=proposal.Token)throw new Exception("Missing notice over chart");
                Send("sail",1);
                if(!AnswerCourse(SButton.N))throw new Exception("Keyboard veto unavailable over chart: "+Game1.keyboardDispatcher?.Subscriber);
                stage[1]=62;return;
            }
            if(i==0&&stage[0]==61&&stage[1]==62&&Trip.Course==null&&DepartureBlocker(Trip)==null)
            {
                Dispatch(retry!);
                if(Trip.Area!=-1||Trip.Course!=null||p.Stamina!=hostEnergy||ReadSailReply(crewIds[1])?.Accepted!=false)
                    throw new Exception("Veto, competing request or retry mutated the route");
                Log("Guest veto, competing course and stale replay rejected with no charge");
                Active.Value!.RequestChartTrip(0,3);
                if(Trip.Course==null)throw new Exception("Departure not staged: "+ReadSailReply(p.UniqueMultiplayerID)?.Reason);
                Send("veto",item:cancelled);
                if(Trip.Course==null)throw new Exception("Stale veto cancelled a new route");
                firstCountdown=Environment.TickCount64;
                Game1.MasterPlayer.modData[Sea.Key+"part3"]="1";
                stage[0]=63;return;
            }
            if(i==0&&stage[0]==63&&Trip.Area==0)
            {
                if(Environment.TickCount64-firstCountdown<10000||Trip.Course!=null)throw new Exception("Incomplete departure notice");
                if(!Trip.Participants.ToHashSet().SetEquals(crewIds))throw new Exception("Sailors missing at departure");
                if(Trip.Energy!=60||hostEnergy-p.Stamina!=60)throw new Exception("Wrong navigator launch fare");
                if(Trip.Area!=0||Trip.Departure!=null)throw new Exception("Physically aboard crew could not depart");
                stage[0]=26;return;
            }
            if(i==1&&stage[i]==62&&Trip.Area==0&&Active.Value?.TestArea==0)
            {
                if(Game1.currentLocation.Name!=Cabin)throw new Exception("Cabin guest was displaced during crossing");
                if(p.Stamina!=passengerEnergy)throw new Exception("Passenger paid launch fare");
                Log("Cabin guest sailed in place without paying the navigator's fare");
                if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                Game1.warpFarmer(Boat,24,18,2);stage[1]=26;return;
            }
            if(stage[i]==26&&Trip.Area==0&&Game1.currentLocation.Name==Boat&&Context.IsPlayerFree)
            {
                // Wait for the local Voyage to consume the matching arrival
                // (the physical warp and region sync are distinct native ticks).
                if(Active.Value?.TestArea!=0)return;
                if(i==0&&Active.Value.TestDepth!=12)
                    throw new Exception($"Initial navigator chart aim lost: {Active.Value.TestDepth}");
                if(i==1&&Active.Value.TestDepth!=8)
                    throw new Exception("Navigator aim was incorrectly applied to another sailor");
                Active.Value.CheckCrewSonar();
                crewTracks[i]=Active.Value.TestTrack;
                if(crewTracks[1-i]!=null)
                {
                    if(ReferenceEquals(crewTracks[0],crewTracks[1]))throw new Exception("Crew shares aim state");
                    var own=crewTracks[i]!;
                    for(int t=0;t<120;t++)own.Step(3,1,0,.05f);
                    if(own.Accuracy!=0||crewTracks[1-i]!.Accuracy!=1)throw new Exception("Cross-screen drift");
                    own.Reset();
                    Log("Independent crew aim verified");
                }
                Log("Rodless novice physically boarded at shared destination");
                // Keep the host below Fishing 10 throughout the voyage;
                // farmhand can later improve personal depth for the sleep test.
                if(i==1){p.fishingLevel.Value=10;p.experiencePoints[1]=40000;}
                Game1.warpFarmer(Cabin,10,7,2);stage[i]=3;return;
            }
            if(stage[i]==3&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {cash[i]=p.Money;Log("deposit "+cash[i]+" separate="+p.useSeparateWallets);Send("deposit",1,p.Items[1].QualifiedItemId,2,i+1);stage[i]++;return;}
            if(stage[i]==4&&Trip.Cargo.Count==2&&p.Items[1]==null&&!TransferPending)
            {
                var lot=Trip.LastPacked[p.UniqueMultiplayerID];
                Send("withdraw",lot.Price,lot.Id,lot.Quality,lot.Count);
                if(i==1)
                {
                    // The host will process this on its next tick. Fill the
                    // farmhand backpack after submission, before the reply.
                    filled=Enumerable.Range(0,p.Items.Count).Where(j=>p.Items[j]==null).ToArray();
                    foreach(int j in filled)p.Items[j]=ItemRegistry.Create("(O)388",999);
                    stage[i]=24;
                }
                else stage[i]=14;
                return;
            }
            if(stage[i]==24&&!Trip.LastPacked.ContainsKey(p.UniqueMultiplayerID))
            {
                if(!TransferPending||p.Items.Any(it=>it?.ItemId==Sea.Id(0)))
                    throw new Exception("Full farmhand backpack did not retain accepted withdrawal");
                foreach(int j in filled)p.Items[j]=null;
                Log("deferred withdrawal retained");stage[i]=14;return;
            }
            if(stage[i]==14&&!TransferPending&&!Trip.LastPacked.ContainsKey(p.UniqueMultiplayerID))
            {
                int slot=p.Items.ToList().FindIndex(it=>it?.ItemId==Sea.Id(0));
                if(slot<0||p.Items[slot].Stack!=i+1||p.Items[slot].Quality!=2)throw new Exception("Withdrawal quantity or quality");
                Log("withdraw OK");Send("deposit",slot,p.Items[slot].QualifiedItemId,2,i+1);stage[i]=15;return;
            }
            if(stage[i]==15&&Trip.Cargo.Count==2&&!TransferPending)
            {
                if(i==0){hostEnergy=p.Stamina;Game1.MasterPlayer.modData[Sea.Key+"part4"]="1";stage[0]=5;}
                else if(stage[0]==5&&Shared("part4")=="1"&&DepartureBlocker(Trip)==null)
                {
                    passengerEnergy=p.Stamina;
                    Active.Value!.OpenChart();Active.Value.RequestChartTrip(1,0);
                    remoteCourseToken=Active.Value.TestPendingSailToken??throw new Exception("Guest chart did not request a leg");
                    stage[1]=5;
                }
                return;
            }
            if(i==1&&stage[1]==5&&ReadSailReply(crewIds[1]) is {Accepted:false} denied&&denied.Token==remoteCourseToken)
                throw new Exception("Guest sailing rejected: "+denied.Reason);
            if(stage[i]==5&&Trip.Area==1&&Active.Value?.Region==1)
            {
                if(i==0&&Level(p)!=0)throw new Exception("Novice navigator lost personal rank");
                if(Trip.Navigator!=crewIds[1]||Trip.Crew.Count!=2)throw new Exception("Second boarder could not steer");
                if(i==0&&p.Stamina!=hostEnergy)throw new Exception("Host paid a passenger fare");
                if(i==1)
                {
                    var net=Trip.Cargo.Single(l=>l.Quality==0);
                    var predicted=TrawlHaul.Select(Sea.Chart((long)Game1.uniqueIDForThisGame,(int)Game1.stats.DaysPlayed)[1],
                        Sea.Limit(Level(p),Shared("part5")=="1"),Game1.currentSeason,Game1.timeOfDay,Game1.isRaining,false);
                    if(passengerEnergy-p.Stamina!=60||predicted==null||Trip.TrawlDay!=Game1.Date.TotalDays
                        ||net.Owner!=p.UniqueMultiplayerID||net.Id!="(O)"+predicted.ItemId||net.Count!=predicted.Count
                        ||net.Price!=PortPrice((StardewValley.Object)predicted.Stack(),p.UniqueMultiplayerID)
                        ||Trip.Cargo.Count!=3||p.Items.CountId(net.Id)!=0)
                        throw new Exception($"Guest fare or reef trawl wrong: {passengerEnergy} -> {p.Stamina}, {net}");
                    guestTrawlValue=net.Price*net.Count;
                    Log("Guest steered with host aboard, paid 60 and deposited the trawl in ship cargo");
                    if(Game1.activeClickableMenu==Active.Value)Game1.exitActiveMenu();
                    if(Game1.currentLocation.Name==Boat){Game1.warpFarmer(Cabin,10,7,2);stage[i]=64;return;}
                }
                Log("route OK");
                if(i==0){Active.Value.OpenDeck();stage[i]=16;}
                else stage[i]++;
                return;
            }
            if(i==1&&stage[i]==64&&Context.IsPlayerFree&&Game1.currentLocation.Name==Cabin){stage[1]=6;return;}
            if(stage[i]==16&&seenDeck){Game1.activeClickableMenu=new Ledger(null);stage[i]=17;return;}
            if(stage[i]==17&&seenCargo){Game1.exitActiveMenu();stage[i]=6;return;}
            if(stage[i]==6&&stage.All(x=>x>=6&&x<14)&&e.IsMultipleOf(30)){
                Active.Value!.TestSelectDepth(i==0?12:25);
                Log("ready to sleep "+p.Stamina);
                p.setTileLocation(new Vector2(4,6));
                Interact(Bunk);
                Game1.exitActiveMenu();Game1.dialogueUp=false;p.CanMove=true;
                p.newLevels.Clear();Game1.endOfNightMenus.Clear();
                stage[i]=7;
                Game1.currentLocation.answerDialogueAction("Sleep_Yes",Array.Empty<string>());
                return;
            }
            if(stage[i]==7&&Game1.dayOfMonth==2&&Active.Value!=null&&Context.IsPlayerFree&&Game1.currentLocation.Name==Cabin&&Trip.Area==1&&Trip.Cargo.Count==3){
                if(Active.Value.TestDepth!=(i==0?12:25))throw new Exception("Personal depth lost overnight");
                if(Trip.NightsAtSea!=1||Trip.PassageCost(0)!=27)throw new Exception("Missing first night discount");
                // Stand at the helm before measuring energy. Staying in bed
                // in multiplayer regenerates stamina during the network delay.
                if(i==1){p.setTileLocation(new Vector2(7,7));p.isInBed.Value=false;}
                Log("awake in cabin at saved depth "+Active.Value.TestDepth);
                stage[i]=9;
            }
            if(i==0&&stage.All(x=>x==9)&&e.IsMultipleOf(120))
            {
                completedTrip=Trip.Id;
                // Host leaves first without returning everyone. The remaining
                // farmhand keeps the voyage.
                Game1.warpFarmer("Beach",43,35,1);stage[0]=27;return;
            }
            if(i==0&&stage[i]==27&&Game1.currentLocation.Name=="Beach"&&!Trip.Includes(crewIds[0])&&Context.IsPlayerFree)
            {
                if(Trip.Id!=completedTrip||Trip.Crew.Count!=1||!Trip.Includes(crewIds[1]))
                    throw new Exception("Voyage returned while a sailor remained");
                UsePier();
                Send("join"); // Exercise the authoritative guard as well as the menu.
                if(Trip.Includes(crewIds[0])||Active.Value!=null||Trip.Id!=completedTrip)
                    throw new Exception("Offshore boarding was accepted");
                Log("Shore rejoin refused; voyage retained");rosterTick=tick;stage[0]=28;return;
            }
            if(i==1&&stage[i]==9&&stage[0]==28)
            {
                // The host publishes the roster and then advances the shared
                // test phase, but net-field replication reaches the guest on
                // a later tick. Wait for THAT exact roster, not merely the
                // in-process test coordinator's phase change.
                if(Trip.Id!=completedTrip||Trip.Crew.Count!=1||!Trip.Includes(crewIds[1]))
                {
                    if(tick>rosterTick+180)
                        throw new Exception($"Crew roster did not replicate: trip={Trip.Id} crew={string.Join(',',Trip.Crew)}");
                    return;
                }
                if(!OnShip(p))throw new Exception("Remaining farmhand lost access");
                Log("Sole remaining farmhand retained access");
                // Send two chart selections before the first reply can reach
                // this remote screen. The second UI click must not replace
                // request A. A directly injected stale order B separately
                // exercises the host's exact leg rejection.
                passengerEnergy=p.Stamina;
                remoteCourseLeg=Trip.Leg+1;
                Interact(Helm);
                if(Active.Value==null||Game1.activeClickableMenu!=Active.Value)throw new Exception("Remote helm did not open");
                Active.Value.RequestChartTrip(0,3);
                remoteCourseToken=Active.Value.TestPendingSailToken??throw new Exception("Missing pending remote course");
                Active.Value.OpenChart();
                Active.Value.RequestChartTrip(0,0);
                if(Active.Value.TestPendingSailToken!=remoteCourseToken)
                    throw new Exception("Second chart click replaced pending aim");
                staleCourseToken=Guid.NewGuid().ToString("N");
                var staleCourse=CreateSailOrder(0,staleCourseToken);
                if(staleCourse.Count!=remoteCourseLeg-1)throw new Exception("Expected pre-replication leg for rapid B");
                Dispatch(staleCourse);
                stage[1]=33;return;
            }
            if(i==1&&stage[1]==33&&Trip.Leg>=remoteCourseLeg&&Active.Value?.TestArea==0&&Context.IsPlayerFree)
            {
                if(Trip.Leg!=remoteCourseLeg||Trip.NavigationRequest!=remoteCourseToken||Active.Value.TestDepth!=12)
                    throw new Exception("Rapid remote requests changed accepted leg/aim");
                var reply=ReadSailReply(p.UniqueMultiplayerID);
                if(reply?.Token!=staleCourseToken||reply.Accepted)
                    return;
                if(Trip.Energy!=27||passengerEnergy-p.Stamina!=27)
                    throw new Exception($"New navigator must pay the discounted fare once: {passengerEnergy} -> {p.Stamina}");
                var extra=Trip.Cargo.Where(l=>l.Quality==0&&l.Owner==p.UniqueMultiplayerID).Sum(l=>l.Price*l.Count);
                if(Trip.TrawlDay!=Game1.Date.TotalDays||extra<=guestTrawlValue
                    ||Trip.Cargo.Count!=4)throw new Exception("Missing second regional trawl or duplicate haul");
                guestTrawlValue=extra;
                Log("Rapid remote course A retained; stale B rejected");
                // Stardew's real local multiplayer disconnect path. The
                // last sailor disappears while still on the boat.
                stage[1]=29;Log("Last sailor disconnecting");
                GameRunner.instance.RemoveGameInstance(Game1.game1);return;
            }
            if(i==0&&stage[0]==28&&stage[1]==29&&Trip.Id=="")
            {
                if(Trip.Crew.Count!=0||Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==crewIds[1]))
                    throw new Exception("Final disconnect did not retire roster");
                if(!busyReturnObserved)throw new Exception("Host event/transition gate blocked automatic return");
                Log("Automatic return executed while host-local event gate was active");
                var offline=Game1.getAllFarmers().Single(f=>f.UniqueMultiplayerID==crewIds[1]);
                if(p.Money!=cash[0]+187||offline.Money!=cash[1]+374+guestTrawlValue)
                    throw new Exception("Automatic return payout mismatch");
                if(!Game1.MasterPlayer.modData.TryGetValue(Receipt+crewIds[1],out var report)||
                    System.Text.Json.JsonSerializer.Deserialize<Expedition>(report)?.Id!=completedTrip)
                    throw new Exception("Offline sailor's receipt missing");
                // Simulate a saved voyage with only the offline farmhand.
                // The live receipt from the prior voyage is preserved while
                // this isolated fixture exercises the resume timeout.
                var expired=new Expedition{Id="resume-timeout-fixture",Region=0,Started=Game1.Date.TotalDays,
                    Crew=new(){crewIds[1]}};
                Publish(expired);PrepareResume();ReconcileCrew();
                if(Trip.Id!=expired.Id||!awaitingReconnect.Value.Contains(crewIds[1]))
                    throw new Exception("Saved farmhand-only voyage returned before grace");
                arrivalDeadlines.Value[crewIds[1]]=Environment.TickCount64-1;
                ReconcileCrew();
                if(Trip.Id!=""||Trip.Area!=-1||offline.Money!=cash[1]+374+guestTrawlValue)
                    throw new Exception("Expired saved voyage was not returned exactly once");
                Game1.MasterPlayer.modData[Receipt+crewIds[1]]=report;
                Log("Saved offline crew grace and timeout OK");
                settledTick=tick;stage[0]=30;Log("Final disconnect auto-return settled both wallets");return;
            }
            if(i==0&&stage[0]==30&&tick>settledTick+30)
            {
                if(p.Money!=cash[0]+187||Trip.Id!="")throw new Exception("Duplicate settlement");
                if(Game1.activeClickableMenu is Ledger)Game1.activeClickableMenu.exitThisMenu();
                if(!Context.IsPlayerFree)return;
                stage[0]=8;stage[1]=10;selected=false;rejoined=true;
                GameRunner.instance.AddGameInstance(PlayerIndex.Two);return;
            }
            if(i==1&&stage[i]==10&&rejoined&&Game1.activeClickableMenu is Ledger)
            {
                if(p.UniqueMultiplayerID!=crewIds[1]||p.Money!=cash[1]+374+guestTrawlValue||Trip.Id!="")
                    throw new Exception("Offline payout/receipt lost or duplicated on reconnect");
                Game1.activeClickableMenu.exitThisMenu();stage[1]=8;Log("Reconnect receipt OK");return;
            }
            if(i==1&&stage[i]==8&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree)
                p.setTileLocation(new Vector2(43,35));
            if(i==0&&stage.All(s=>s==8)&&!Game1.MasterPlayer.modData.ContainsKey(Receipt+crewIds[0])
                &&!Game1.MasterPlayer.modData.ContainsKey(Receipt+crewIds[1]))
            {
                if(Trip.Id!=""||Trip.Area!=-1||Trip.PortEpoch=="")throw new Exception("Returned boat not at port");
                var guest=Game1.getOnlineFarmers().Single(f=>f.UniqueMultiplayerID==crewIds[1]);
                if(!AtPier(guest))return;
                // A returned ship permits fresh boarding. Concurrent orders
                // created against the SAME empty port epoch must both join.
                var emptyOrder=CreateJoinOrder();
                p.setTileLocation(new Vector2(43,35));Execute(p,emptyOrder);
                if(Trip.Area!=-1||!Trip.Includes(crewIds[0]))throw new Exception("Returned ship blocked boarding");
                var tripA=Trip.Id;
                var delayedA=new Order("join",tripA,Item:Trip.PortEpoch,Quality:emptyOrder.Quality+1,Day:Game1.Date.TotalDays);
                Execute(guest,emptyOrder);
                if(Trip.Id!=tripA||Trip.Crew.Count!=2||!Trip.Includes(crewIds[1]))
                    throw new Exception("Concurrent empty-port orders did not share one expedition");
                if(Occupants().Count!=0)
                    throw new Exception("Pending shore seats counted as passengers");
                var oldCancel=new Order("cancelBoarding",tripA,Quality:emptyOrder.Quality,Day:Game1.Date.TotalDays);
                Execute(guest,oldCancel);
                Execute(guest,emptyOrder);
                if(Trip.Crew.Count!=1||Trip.Includes(crewIds[1]))throw new Exception("Duplicate join resurrected cancelled individual seat");
                Execute(guest,delayedA);
                if(Trip.Crew.Count!=2||!Trip.Includes(crewIds[1]))throw new Exception("Fresh join in same port epoch rejected");
                Execute(guest,oldCancel);
                if(Trip.Crew.Count!=2||!Trip.Includes(crewIds[1]))throw new Exception("Old cancellation removed fresh seat in same port epoch");
                // A repeated fresh join command while already seated must not change the actual seat token.
                Execute(guest,delayedA with {Quality=delayedA.Quality+1});
                Execute(guest,new Order("cancelBoarding",tripA,Quality:delayedA.Quality,Day:Game1.Date.TotalDays));
                if(Trip.Crew.Count!=1||Trip.Includes(crewIds[1]))throw new Exception("Current cancellation did not remove active seat");
                Send("cancelBoarding");
                if(Trip.Id!=""||Trip.PortEpoch==emptyOrder.Item)throw new Exception("Port epoch did not rotate on cancellation");
                Execute(p,emptyOrder);
                Execute(p,delayedA);
                if(Trip.Id!="")throw new Exception("Delayed old port order resurrected voyage");
                Execute(p,CreateJoinOrder());
                if(Trip.Id==""||Trip.Id==tripA||Trip.Crew.Count!=1)throw new Exception("New port voyage unavailable");
                Execute(guest,emptyOrder);
                Execute(guest,delayedA);
                if(Trip.Crew.Count!=1||Trip.Includes(crewIds[1]))throw new Exception("Old port order joined a new voyage");
                Send("cancelBoarding");
                if(Trip.Id!="")throw new Exception("Could not cancel new port seat");
                Log("Concurrent current port orders accepted; previous epoch rejected after cancellation and new arrival");
                // Board the host first to test the later boarder.
                Execute(p,CreateJoinOrder());
                stage[0]=55;stage[1]=55;return;
            }
            if(i==0&&stage[0]==55&&OnShip(p)&&Context.IsPlayerFree)
            {stage[0]=45;return;}
            if(i==1&&stage[1]==55&&stage[0]==45&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree)
            {Send("join");stage[1]=45;return;}
            if(i==0&&stage[i]==45&&stage[1]==45&&Trip.Crew.Count==2&&AllCrewAboard(Trip)&&DepartureBlocker(Trip)==null)
            {
                if(!OnShip(p)||Trip.Crew.Count!=2)throw new Exception("Not physically boarded");
                Send("sail",0);
                if(Trip.Area!=-1||Trip.Course==null)throw new Exception("Missing departure notice");
                stage[0]=65;return;
            }
            if(i==0&&stage[0]==65&&Trip.Area==0)
            {
                if(Trip.TrawlDay!=null)throw new Exception("Changing navigator duplicated the daily trawl");
                stage[0]=46;return;
            }
            if(i==1&&stage[i]==45&&Trip.Area==0)
            {
                if(!OnShip(p))throw new Exception("Guest left behind");
                stage[1]=46;return;
            }
            if(i==1&&stage[i]==46&&stage[0]==46&&Trip.Course==null&&DepartureBlocker(Trip)==null)
            {
                returningTrip=Trip.Id;
                Send("return");stage[1]=66;return;
            }
            if(i==0&&stage[0]==46&&Trip.Course is {Home:true} home)
            {
                if(Trip.Id!=returningTrip||home.Confirmed.Count!=1||!home.Confirmed.Contains(crewIds[1]))
                    throw new Exception("Return lacked consent");
                Send("agree",item:cancelled);
                if(Trip.Course?.Confirmed.Count!=1)throw new Exception("Stale confirmation accepted");
                if(shownCourse.Value!=home.Token)return;
                if(!AnswerCourse(SButton.RightStick))throw new Exception("Return approval unavailable: "+Game1.keyboardDispatcher?.Subscriber);
                stage[0]=67;return;
            }
            if(i==0&&stage[0]==67&&Trip.Area<0)
            {
                if(Trip.Id==returningTrip||Trip.Crew.Count!=2||!OnShip(p))
                    throw new Exception("Return failed to keep the crew aboard in a fresh lobby");
                Log("Guest return waited for host confirmation; no second trawl");
                dockedDay=Game1.Date.TotalDays;Log("Return retained crew and opened a fresh docked lobby");stage[0]=47;return;
            }
            if(stage[i]==66&&i==1&&Trip.Area<0&&Trip.Crew.Count==2)
                {if(!OnShip(p))throw new Exception("Returning guest ejected");stage[1]=47;return;}
            if(stage[i]==47&&Game1.activeClickableMenu is Ledger)
            {Game1.activeClickableMenu.exitThisMenu();return;}
            if(stage[i]==47&&Trip.Area<0&&OnShip(p)&&Context.IsPlayerFree&&!Game1.MasterPlayer.modData.ContainsKey(Receipt+p.UniqueMultiplayerID))
            {
                Game1.warpFarmer(Cabin,4,8,1);stage[i]=54;return;
            }
            if(stage[i]==54&&stage.All(n=>n is 54 or 56)&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {
                p.setTileLocation(new Vector2(Bunk.X,Bunk.Y+1));
                Interact(Bunk);
                Game1.exitActiveMenu();Game1.dialogueUp=false;p.CanMove=true;
                p.newLevels.Clear();Game1.endOfNightMenus.Clear();
                stage[i]=56;
                Game1.currentLocation.answerDialogueAction("Sleep_Yes",Array.Empty<string>());
                return;
            }
            if(stage[i]==56&&Game1.Date.TotalDays>dockedDay&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree&&Active.Value!=null)
            {
                if(!OnShip(p)||Trip.Area!=-1||Trip.Crew.Count!=2)
                    throw new Exception("Docked sleep lost the shared lobby");
                Log("Docked sleep resumed aboard");
                if(i==0)Game1.warpFarmer(Boat,19,18,2);
                stage[i]=57;return;
            }
            if(i==1&&stage[i]==57&&stage[0]==57&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {
                p.setTileLocation(Helm.Location.ToVector2());
                Interact(Helm);
                if(Game1.activeClickableMenu is not Voyage chart)
                    throw new Exception("Cabin helm chart unavailable");
                if(TransferPending)throw new Exception("Unexpected transfer before docked exit");
                p.modData[Outbox]="pending-test";
                try
                {
                    chart.Return();
                    if(Game1.activeClickableMenu!=chart||Game1.locationRequest!=null)
                        throw new Exception("Pending transfer allowed docked exit");
                    if(!chart.TestExitNotice.Contains("ledger"))
                        throw new Exception("Missing pending transfer exit feedback");
                }
                finally{p.modData.Remove(Outbox);}
                chart.Return();
                stage[i]=58;return;
            }
            if(i==0&&stage[i]==57&&stage[1]==58&&OnShip(p)&&!Trip.Includes(crewIds[1])&&Context.IsPlayerFree)
            {
                Send("sail",0);
                if(Trip.Area!=0||Trip.Crew.Count!=1)throw new Exception("Shore farmer affected solo departure");
                if(Trip.NightsAtSea!=0||Trip.Energy!=60)throw new Exception("Port sleep discounted launch");
                stage[0]=59;return;
            }
            if(i==1&&stage[i]==58&&Trip.Area==0)
            {
                if(Game1.currentLocation.Name!="Beach"||Trip.Includes(p.UniqueMultiplayerID))
                    throw new Exception("Shore farmer was pulled into departing ship");
                Log("Shore player stayed ashore");stage[1]=59;return;
            }
            if(i==0&&stage[i]==59&&stage[1]==59)
            {
                Send("return");
                if(Trip.Area!=-1||!OnShip(p))throw new Exception("Solo return failed");
                stage[0]=60;stage[1]=40;return;
            }
            if(i==0&&stage[i]==60)
            {
                if(Game1.activeClickableMenu is Ledger){Game1.activeClickableMenu.exitThisMenu();return;}
                if(!Context.IsPlayerFree||Game1.MasterPlayer.modData.ContainsKey(Receipt+p.UniqueMultiplayerID))return;
                var docked=Trip;
                docked.Cargo.Add(new Lot(p.UniqueMultiplayerID,"(O)"+Sea.Id(0),0,2,125));
                Publish(docked);
                cash[0]=p.Money;
                completedTrip=docked.Id;
                LeaveDockedShip();stage[0]=40;return;
            }
            if(i==1&&stage[i]==40)
            {
                stage[1]=41;GameRunner.instance.RemoveGameInstance(Game1.game1);return;
            }
            if(i==0&&stage[0]==40&&stage[1]==41&&Trip.Id==""&&!Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==crewIds[1]))
            {
                ReconcileCrew();
                if(p.Money!=cash[0]+250||!Game1.MasterPlayer.modData.TryGetValue(Receipt+crewIds[0],out var dockedReport)
                    ||System.Text.Json.JsonSerializer.Deserialize<Expedition>(dockedReport)?.Id!=completedTrip
                    ||Game1.MasterPlayer.modData.ContainsKey(Receipt+crewIds[1]))
                    throw new Exception("Last walk-off did not settle docked cargo exactly once for its owner");
                if(Game1.activeClickableMenu is Ledger)Game1.activeClickableMenu.exitThisMenu();
                Execute(p,new Order("ack","",Item:completedTrip,Day:Game1.Date.TotalDays));
                Log("Last walk-off settled docked cargo once for its owner");
                // 0.0.2 stored shore registrations using the same Region=-1
                // value; never turn those old registrations into a cabin stay
                // or grant a free night's livewell breeding on migration.
                var legacy=new Expedition{Id="legacy-shore-fixture",Region=-1,Started=Game1.Date.TotalDays,
                    Crew=new(){crewIds[0]},PortEpoch="legacy-shore"};
                Publish(legacy);
                string pairKey=Sea.Key+"pair",nightsKey=Sea.Key+"nights",morningKey=Sea.Key+"wellMorning";
                var savedLocal=new Dictionary<string,string?>();
                foreach(string key in new[]{pairKey,nightsKey,morningKey})
                    savedLocal[key]=p.modData.TryGetValue(key,out var val)?val:null;
                p.modData[pairKey]="0";p.modData[nightsKey]="3";p.modData.Remove(morningKey);
                Voyage.LivewellMorning();
                if(p.modData[nightsKey]!="3")throw new Exception("Legacy shore registration earned a docked night");
                foreach(var (key,val) in savedLocal){if(val==null)p.modData.Remove(key);else p.modData[key]=val;}
                PrepareResume();
                if(Trip.Id!=""||Trip.PortEpoch==legacy.PortEpoch||Game1.currentLocation.Name!="Beach")
                    throw new Exception("Legacy shore registration became a cabin stay");
                Log("Legacy shore registration retired without an overnight reward");
                var saved=new Expedition{Id="resume-late-fixture",Region=1,Started=Game1.Date.TotalDays,
                    Crew=new(){crewIds[1]}};
                Publish(saved);PrepareResume();ReconcileCrew();
                if(Trip.Id!=saved.Id||!Trip.Embarking.Contains(crewIds[1]))
                    throw new Exception("Saved crew not reserved for late reconnect");
                stage[0]=41;stage[1]=42;selected=false;
                GameRunner.instance.AddGameInstance(PlayerIndex.Two);return;
            }
            // A guest may process world-ready/empty-trip ticks before the
            // host's saved-crew grant replicates. The local flag must not
            // determine the authoritative resume destination.
            if(i==1&&stage[i]==42)resume.Value=false;
            if(i==1&&stage[i]==42&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {
                if(p.UniqueMultiplayerID!=crewIds[1]||Trip.Id!="resume-late-fixture"||!Trip.Includes(crewIds[1]))
                    throw new Exception("Saved sailor did not reclaim their seat");
                Log("Saved farmhand-only late reconnect resumed cabin");
                Game1.warpFarmer("Beach",43,35,1);stage[1]=43;return;
            }
            if(i==1&&stage[i]==43&&Game1.activeClickableMenu is Ledger)
            {
                if(Trip.Id!=""||Trip.Area!=-1||p.Money!=cash[1]+374+guestTrawlValue)throw new Exception("Saved trip repeated payout");
                Game1.activeClickableMenu.exitThisMenu();stage[1]=44;return;
            }
            if(i==0&&stage[0]==41&&stage[1]==44&&!Game1.MasterPlayer.modData.ContainsKey(Receipt+crewIds[1]))
            {Log("PASS");Game1.game1.Exit();}
        }catch(Exception ex){Log(ex.ToString());Game1.game1.Exit();}
        };
    }
}
