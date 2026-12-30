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
        int[] filled=Array.Empty<int>();
        bool seenDeck=false,seenCargo=false;
        int[] buildPhase=new int[2];
        int houseCash=0;
        long[] crewIds=new long[2];
        bool rejoined=false,postTickRegistered=false,hostEventFixture=false,hostEventPrevious=false,busyReturnObserved=false;
        int settledTick=0,captainHandoffTick=0;
        string completedTrip="",remoteCourseToken="",staleCourseToken="";
        int remoteCourseLeg=0;
        float timeoutStamina=0;
        int timeoutLeg=0,timeoutCargo=0,timeoutCrew=0;
        string timeoutFare="",timeoutTrip="";
        Order? blockedCourseA=null;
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
            if(i==0&&++tick>9000){Log("FAIL Timeout");Game1.game1.Exit();return;}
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
            if(e.IsMultipleOf(120))Log($"stage={stage[i]} mode={Game1.gameMode} menu={Game1.activeClickableMenu} free={Context.IsPlayerFree} map={Game1.currentLocation?.Name} cargo={(Context.IsWorldReady?Trip.Cargo.Count:-1)} item={Game1.player?.Items.ElementAtOrDefault(1)?.DisplayName}");
            if(i>0&&Game1.activeClickableMenu is FarmhandMenu fm&&!selected)
            {
                var slots=Helper.Reflection.GetField<List<LoadGameMenu.MenuSlot>>(fm,"menuSlots").GetValue();
                if(slots.Count>0&&slots[0] is FarmhandMenu.FarmhandSlot slot){
                    slot.Farmer.Name="Mate";slot.Farmer.isCustomized.Value=true;
                    Log("select");selected=true;slot.Activate();
                }
            }
            if(stage[i]==7&&e.IsMultipleOf(60)&&Game1.activeClickableMenu is LevelUpMenu or DialogueBox)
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
                    if(ReadBuild("(O)388")!=42||p.Items.CountId("(O)388")!=0)throw new Exception("Unqualified host delivery");
                    if(DeliverParts(p,"v2:200,0,0")||ReadBuild("(O)388")!=42||Pending)
                        throw new Exception("Stale overlapping offer changed construction");
                    if(DeliverParts(p,"0,0,0")||DeliverParts(p,"v2:0,0,0"))
                        throw new Exception("Legacy/empty donation accepted");
                    buildPhase[0]=1;return;
                }
                if(i==1&&buildPhase[i]==0&&ReadBuild("(O)388")==42)
                {
                    if(FarmRank<13)throw new Exception("Qualifying farmhand's route unlock was not shared");
                    p.fishingLevel.Value=0;p.experiencePoints[1]=0;
                    p.Items[2]=ItemRegistry.Create("(O)388",158);
                    p.Items[3]=ItemRegistry.Create("(O)709",50);
                    p.Items[4]=ItemRegistry.Create("(O)335",10);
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
                    AdvanceBuild(Game1.Date.TotalDays+1);
                    for(int n=1;n<=2;n++)
                    {
                        if(Stage!=n)throw new Exception("Incorrect shared stage");
                        foreach(var part in Steps[n].Parts)p.addItemToInventoryBool(ItemRegistry.Create(part.Id,part.Count));
                        Donate();if(!Pending)throw new Exception("Shared stage delivery");
                        AdvanceBuild(Game1.Date.TotalDays+1);
                    }
                    // First use the separate wallet for a partial gold payment.
                    buildPhase[0]=2;return;
                }
                if(i==1&&buildPhase[i]==2&&Stage==3)
                {
                    p.Money=10000;Donate();buildPhase[1]=3;return;
                }
                if(i==1&&buildPhase[i]==3&&ReadBuild("g")==10000&&!TransferPending)
                {
                    if(p.Money!=0)throw new Exception("Separate wallet was not charged once");
                    buildPhase[i]=5;return;
                }
                if(i==0&&buildPhase[i]==2&&buildPhase[1]==5)
                {
                    p.useSeparateWallets=false;p.Money=20000;
                    houseCash=p.Money;buildPhase[0]=3;return;
                }
                if(i==1&&buildPhase[i]==5&&!p.useSeparateWallets&&p.Money==20000)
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
                    if(!Pending||p.Money!=houseCash-15000)throw new Exception("Shared wallet payment");
                    if(!Game1.getAllFarmers().Any(f=>f!=p&&f.modData.ContainsKey(Sea.Key+"seen-migration-fixture")))return;
                    AdvanceBuild(Game1.Date.TotalDays+1);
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
                UsePier();stage[i]=i==1?20:2;return;
            }
            if(stage[i]==20&&Active.Value!=null)
            {
                Game1.exitActiveMenu();Active.Value=null;resume.Value=true;
                Game1.warpFarmer("Farm",64,15,2);stage[i]=21;return;
            }
            if(stage[i]==21&&!Trip.Includes(p.UniqueMultiplayerID)&&Trip.Crew.Count==1)
            {
                Log("unlaunched seat released");Game1.warpFarmer("Beach",43,35,1);stage[i]=22;return;
            }
            if(stage[i]==22&&Game1.currentLocation.Name=="Beach"&&Context.IsPlayerFree&&Built)
            {Log("boarding "+p.UniqueMultiplayerID);UsePier();stage[i]=2;return;}
            if(stage[i]==2&&Active.Value!=null&&stage[1]!=21&&stage[1]!=22&&Trip.Crew.Count==2)
            {
                crewIds[i]=p.UniqueMultiplayerID;
                if(Level(p)!=0||p.Items.Any(it=>it is FishingRod)||!Trip.Includes(p.UniqueMultiplayerID))
                    throw new Exception("Expected rodless novice in crew");
                if(i==1)
                {
                    // An ordinary menu blocks departure readiness. The host
                    // must keep the vessel in port until the player closes it.
                    Game1.activeClickableMenu=new Ledger(null);stage[i]=31;return;
                }
                if(stage[1]!=31||Game1.getOnlineFarmers().First(f=>f.UniqueMultiplayerID==crewIds[1])
                    .modData.ContainsKey(ReadyKey))return;
                if(!AtHelm||!RouteUnlocked(0)||!RouteUnlocked(1)||RouteUnlocked(2))
                    throw new Exception("Shared route progression");
                blockedCourseA=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                Dispatch(blockedCourseA);
                blockedReplyA=ReadSailReply(p.UniqueMultiplayerID);
                if(blockedReplyA?.Token!=blockedCourseA.Item||blockedReplyA.Accepted)
                    throw new Exception("Blocked route A did not reject");
                var blockedCourseB=CreateSailOrder(0,Guid.NewGuid().ToString("N"));
                Dispatch(blockedCourseB);
                var blockedReplyB=ReadSailReply(p.UniqueMultiplayerID);
                if(blockedReplyB?.Token!=blockedCourseB.Item||blockedReplyB.Accepted||Trip.Area>=0||Trip.Crew.Count!=2)
                    throw new Exception("Blocked route B did not reject");
                Log("Blocking menu prevented departure");stage[0]=31;return;
            }
            if(i==1&&stage[i]==31&&stage[0]==31)
            {
                Game1.activeClickableMenu?.exitThisMenu();stage[1]=32;return;
            }
            if(i==0&&stage[i]==31&&stage[1]==32&&DepartureBlocker(Trip)==null)
            {
                Dispatch(blockedCourseA!);
                if(Trip.Area>=0||ReadSailReply(p.UniqueMultiplayerID)!=blockedReplyA)
                    throw new Exception("Previously rejected command resurrected after blocker cleared");
                Log("Rejected route A remained terminal after B and readiness change");
                for(int n=0;n<33;n++)Dispatch(CreateSailOrder(2,Guid.NewGuid().ToString("N")));
                var history=ReadSailHistory(p.UniqueMultiplayerID);
                int highest=history.Highest;
                if(history.Recent.Count!=32||history.Recent.Any(r=>r.Token==blockedCourseA!.Item))
                    throw new Exception("Sailing terminal history did not stay bounded");
                Dispatch(blockedCourseA!);
                if(Trip.Area>=0||ReadSailReply(p.UniqueMultiplayerID)?.Accepted!=false||ReadSailHistory(p.UniqueMultiplayerID).Highest!=highest)
                    throw new Exception("Evicted stale rejected order was re-admitted");
                Send("sail",2);
                if(Trip.Area>=0)throw new Exception("Locked route accepted");
                Active.Value!.OpenChart();
                Active.Value.RequestChartTrip(0,3); // 12m coastal fish vs default 8m, reachable at Fishing 0.
                if(Trip.Area>=0||Trip.Departure==null)throw new Exception("Departure did not reserve physical boarding");
                stage[0]=34;return;
            }
            if(i==1&&stage[i]==32&&Trip.Departure!=null&&Trip.Area<0)
            {
                // Readiness was advertised, then an ordinary menu opened
                // before the authoritative reservation reached this screen.
                Game1.activeClickableMenu=new Ledger(null);stage[1]=35;return;
            }
            if(i==0&&stage[i]==34&&stage[1]==35&&Aboard(Game1.currentLocation.Name))
            {
                if(Trip.Area>=0||Trip.Departure==null||Game1.getOnlineFarmers().Single(f=>f.UniqueMultiplayerID==crewIds[1])
                    .currentLocation?.Name!="Beach")
                    throw new Exception("Stale readiness allowed departure without the passenger");
                Log("Post-readiness menu race held physical departure at port");
                var rod=new FishingRod(3);
                p.Items[0]=rod;p.CurrentToolIndex=0;
                float energy=p.Stamina;
                p.UsingTool=true;
                rod.beginUsing(Game1.currentLocation,(int)p.Position.X,(int)p.Position.Y,p);
                rod.DoFunction(Game1.currentLocation,(int)p.Position.X,(int)p.Position.Y,0,p);
                if(p.UsingTool||rod.isTimingCast||rod.isFishing||p.Stamina!=energy)
                    throw new Exception("Staged fishing cast was not blocked");
                p.Items[0]=null;
                p.setTileLocation(new Vector2(18,17));
                UseCabin();
                if(Game1.locationRequest!=null||Game1.currentLocation.Name!=Boat||Game1.activeClickableMenu!=Active.Value)
                    throw new Exception("Cabin accessible before departure");
                Game1.exitActiveMenu();
                // Deliberately bypass the door only in the disposable fixture
                // to exercise cabin interaction and authoritative transfer guards.
                Game1.warpFarmer(Cabin,10,7,2);stage[0]=48;return;
            }
            if(i==0&&stage[i]==48&&Game1.currentLocation.Name==Cabin&&Context.IsPlayerFree)
            {
                var bin=Bins(Game1.currentLocation).Single();
                p.setTileLocation(new Vector2(bin.X-1,bin.Y));
                Interact(bin);
                if(Game1.activeClickableMenu!=null||CanUseShipBin(p))throw new Exception("Docked ship bin accessible");
                var fish=(StardewValley.Object)p.Items[1]!;
                int count=fish.Stack;
                var cargoOrder=new Order("deposit",Trip.Id,1,fish.QualifiedItemId,fish.Quality,count,Game1.Date.TotalDays);
                Execute(p,cargoOrder);
                SubmitTransfer(cargoOrder);
                if(Pack(p,fish,count)||TransferPending||Trip.Cargo.Count!=0||fish.Stack!=count)
                    throw new Exception("Docked cargo was admitted or debited");
                var bunk=Bunk;
                p.setTileLocation(new Vector2(bunk.X,bunk.Y+1));
                bool inBed=p.isInBed.Value;
                Interact(bunk);
                Game1.currentLocation.answerDialogueAction("Sleep_Yes",Array.Empty<string>());
                if(Game1.activeClickableMenu!=null||Game1.dialogueUp||Game1.newDay||p.isInBed.Value!=inBed)
                    throw new Exception("Docked bed accessible");
                Send("return");
                if(Trip.Id==""||Trip.Area>=0||Trip.Departure==null||Trip.Cargo.Count!=0)
                    throw new Exception("Docked return settled an unstarted voyage");
                Log("Docked casts/cabin/bin/bed/cargo settlement blocked");
                Game1.warpFarmer(Boat,24,18,2);stage[0]=49;return;
            }
            if(i==0&&stage[i]==49&&Game1.currentLocation.Name==Boat&&Context.IsPlayerFree)
            {stage[0]=35;return;}
            if(i==1&&stage[i]==35&&stage[0]==35)
            {
                Game1.activeClickableMenu?.exitThisMenu();stage[1]=36;return;
            }
            if(i==0&&stage[i]==35&&Trip.Area==0){stage[0]=26;return;}
            if(i==1&&stage[i]==36&&Trip.Area==0){stage[1]=26;return;}
            if(stage[i]==26&&Trip.Area==0&&Game1.currentLocation.Name==Boat&&Context.IsPlayerFree)
            {
                // Wait for the local Voyage to consume the matching arrival
                // (the physical warp and region sync are distinct native ticks).
                if(Active.Value?.TestArea!=0)return;
                if(i==0&&Active.Value.TestDepth!=12)
                    throw new Exception($"Initial captain chart aim lost: {Active.Value.TestDepth}");
                if(i==1&&Active.Value.TestDepth!=8)
                    throw new Exception("Captain aim was incorrectly applied to another sailor");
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
            {Log("sync "+Trip.Crew.Count);if(i==0)Send("sail",1);stage[i]=5;return;}
            if(stage[i]==5&&Trip.Area==1&&Active.Value?.Region==1)
            {
                if(i==0&&Level(p)!=0)throw new Exception("Novice captain lost personal rank");
                Log("route OK");
                if(i==0){Active.Value.OpenDeck();stage[i]=16;}
                else stage[i]++;
                return;
            }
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
            if(stage[i]==7&&Game1.dayOfMonth==2&&Active.Value!=null&&Context.IsPlayerFree&&Game1.currentLocation.Name==Cabin&&Trip.Area==1&&Trip.Cargo.Count==2){
                if(Active.Value.TestDepth!=(i==0?12:25))throw new Exception("Personal depth lost overnight");
                Log("awake in cabin at saved depth "+Active.Value.TestDepth);
                stage[i]=9;
            }
            if(i==0&&stage.All(x=>x==9)&&e.IsMultipleOf(120))
            {
                completedTrip=Trip.Id;
                // Host leaves first without returning everyone. The remaining
                // farmhand keeps the voyage and becomes captain.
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
                Log("Shore rejoin refused; voyage retained");captainHandoffTick=tick;stage[0]=28;return;
            }
            if(i==1&&stage[i]==9&&stage[0]==28)
            {
                // The host publishes the roster and then advances the shared
                // test phase, but net-field replication reaches the guest on
                // a later tick. Wait for THAT exact roster, not merely the
                // in-process test coordinator's phase change.
                if(Trip.Id!=completedTrip||Trip.Crew.Count!=1||!Trip.Includes(crewIds[1]))
                {
                    if(tick>captainHandoffTick+180)
                        throw new Exception($"Captain roster did not replicate: trip={Trip.Id} crew={string.Join(',',Trip.Crew)}");
                    return;
                }
                if(!AtHelm||!Aboard(Game1.currentLocation.Name))
                    throw new Exception($"Replicated remaining crew did not become captain: captain={Captain(Trip)} map={Game1.currentLocation.Name}");
                Log("Replicated roster transferred captain to remaining farmhand");
                // Send two chart selections before the first reply can reach
                // this remote screen. The second UI click must not replace
                // request A. A directly injected stale order B separately
                // exercises the host's exact leg rejection.
                remoteCourseLeg=Trip.Leg+1;
                Active.Value!.OpenChart();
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
                if(p.Money!=cash[0]+187||offline.Money!=cash[1]+374)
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
                if(Trip.Id!=""||Trip.Area!=-1||offline.Money!=cash[1]+374)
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
                if(p.UniqueMultiplayerID!=crewIds[1]||p.Money!=cash[1]+374||Trip.Id!="")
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
                p.setTileLocation(new Vector2(43,35));UsePier();
                if(Trip.Area!=-1||!Trip.Includes(crewIds[0]))throw new Exception("Returned ship blocked boarding");
                var tripA=Trip.Id;
                var delayedA=new Order("join",tripA,Item:Trip.PortEpoch,Quality:emptyOrder.Quality+1,Day:Game1.Date.TotalDays);
                Execute(guest,emptyOrder);
                if(Trip.Id!=tripA||Trip.Crew.Count!=2||!Trip.Includes(crewIds[1]))
                    throw new Exception("Concurrent empty-port orders did not share one expedition");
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
                UsePier();
                if(Trip.Id==""||Trip.Id==tripA||Trip.Crew.Count!=1)throw new Exception("New port voyage unavailable");
                Execute(guest,emptyOrder);
                Execute(guest,delayedA);
                if(Trip.Crew.Count!=1||Trip.Includes(crewIds[1]))throw new Exception("Old port order joined a new voyage");
                Send("cancelBoarding");
                if(Trip.Id!="")throw new Exception("Could not cancel new port seat");
                Log("Concurrent current port orders accepted; previous epoch rejected after cancellation and new arrival");
                var concurrent=CreateJoinOrder();
                UsePier();Execute(guest,concurrent);
                if(Trip.Crew.Count!=2)throw new Exception("Cancellation fixture crew");
                stage[0]=45;stage[1]=45;return;
            }
            if(i==0&&stage[i]==45&&stage[1]==45&&DepartureBlocker(Trip)==null)
            {
                timeoutStamina=p.Stamina;timeoutLeg=Trip.Leg;timeoutCargo=Trip.Cargo.Count;timeoutCrew=Trip.Crew.Count;timeoutTrip=Trip.Id;
                timeoutFare=Shared("fare/"+p.UniqueMultiplayerID);
                Send("sail",0);
                if(Trip.Departure==null||Trip.Area>=0)throw new Exception("Cancellation fixture reservation");
                stage[0]=46;return;
            }
            if(i==1&&stage[i]==45&&Trip.Departure!=null&&Trip.Area<0)
            {
                Game1.activeClickableMenu=new Ledger(null);stage[1]=46;return;
            }
            if(i==0&&stage[i]==46&&stage[1]==46&&Aboard(Game1.currentLocation.Name))
            {
                var reserved=Trip.Departure??throw new Exception("Cancellation fixture lost reservation");
                portDepartureDeadline.Value=Environment.TickCount64-1;
                ProgressPortDeparture();
                var reject=ReadSailReply(p.UniqueMultiplayerID);
                if(Trip.Area>=0||Trip.Departure!=null||Trip.Crew.Count!=timeoutCrew||Trip.Id!=timeoutTrip||
                    Trip.Leg!=timeoutLeg||Trip.Cargo.Count!=timeoutCargo||p.Stamina!=timeoutStamina||
                    Shared("fare/"+p.UniqueMultiplayerID)!=timeoutFare||reject?.Token!=reserved.Order.Item||reject.Accepted)
                    throw new Exception("Timed out reservation charged fare, lost cargo, or did not safely cancel");
                stage[0]=47;return;
            }
            if(i==1&&stage[i]==46&&stage[0]==47)
            {
                if(Game1.activeClickableMenu is not Ledger)throw new Exception("Reservation forcibly closed unrelated passenger menu");
                Game1.activeClickableMenu.exitThisMenu();stage[1]=47;return;
            }
            if(i==0&&stage[i]==47&&stage[1]==47&&Game1.currentLocation.Name=="Beach"&&(Context.IsPlayerFree||Game1.activeClickableMenu==Active.Value))
            {
                var guest=Game1.getOnlineFarmers().Single(f=>f.UniqueMultiplayerID==crewIds[1]);
                Execute(guest,new Order("cancelBoarding",Trip.Id,Quality:Trip.SeatSequence.GetValueOrDefault(crewIds[1]),Day:Game1.Date.TotalDays));
                Send("cancelBoarding");
                if(Trip.Id!="")throw new Exception("Port disembarkation after timeout");
                Log("Expired reservation returned staged host to pier without closing guest menu");
                stage[0]=40;stage[1]=40;return;
            }
            if(i==1&&stage[i]==40)
            {
                stage[1]=41;GameRunner.instance.RemoveGameInstance(Game1.game1);return;
            }
            if(i==0&&stage[0]==40&&stage[1]==41&&!Game1.getOnlineFarmers().Any(f=>f.UniqueMultiplayerID==crewIds[1]))
            {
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
                if(Trip.Id!=""||Trip.Area!=-1||p.Money!=cash[1]+374)throw new Exception("Saved trip repeated payout");
                Game1.activeClickableMenu.exitThisMenu();stage[1]=44;return;
            }
            if(i==0&&stage[0]==41&&stage[1]==44&&!Game1.MasterPlayer.modData.ContainsKey(Receipt+crewIds[1]))
            {Log("PASS");Game1.game1.Exit();}
        }catch(Exception ex){Log(ex.ToString());Game1.game1.Exit();}
        };
    }
}
