using StardewValley.Tools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

// Compiled only for the disposable test farm. Never include in distribution builds.
public sealed partial class ModEntry
{
    // Exercise the real owner-side acknowledgement path with a deliberately
    // full backpack. The host has already removed the cargo on its side.
    private void CheckPortSound()
    {
        var beach=Game1.getLocationFromName("Beach");
        if(!Docked||Game1.currentLocation.GetLocationSpecificMusic()!=beach.GetLocationSpecificMusic()||
            Game1.getMusicTrackName(StardewValley.GameData.MusicContext.SubLocation)==OffshoreTheme||
            loop!=null||hit!=null)
            throw new Exception("Offshore audio leaked into port");
    }

    private void VerifyDeferredReceipts(Farmer p)
    {
        var inventory=p.Items.ToArray();
        var data=Game1.MasterPlayer.modData;
        string replyKey=Reply+p.UniqueMultiplayerID;
        string fareKey=FareKey+p.UniqueMultiplayerID;
        string otherFareKey=FareKey+(p.UniqueMultiplayerID+1);
        var saved=new Dictionary<string,string?>();
        foreach(string key in new[]{Outbox,replyKey,fareKey,otherFareKey,PaidFare})
            saved[key]=data.TryGetValue(key,out var old)?old:null;
        float stamina=p.Stamina;
        try
        {
            for(int n=0;n<p.Items.Count;n++)p.Items[n]=ItemRegistry.Create("(O)388",999);
            string fish="(O)"+Sea.Id(0);
            var order=new Order("withdraw","fixture",0,fish,2,3);
            data[Outbox]=System.Text.Json.JsonSerializer.Serialize(new Transfer("withdraw-fixture",order,new()));
            data[replyKey]="withdraw-fixture+";
            SyncTransfers();
            if(!TransferPending||p.Items.Any(i=>i?.QualifiedItemId==fish))
                throw new Exception("Full backpack lost deferred withdrawal");
            // Re-read the persisted ticket on the next tick, just as reconnect
            // does, and ensure it pays out only once after space is available.
            p.Items[0]=null;
            SyncTransfers();SyncTransfers();
            if(TransferPending||!p.Items.Any(i=>i?.QualifiedItemId==fish&&i.Quality==2&&i.Stack==3))
                throw new Exception("Deferred withdrawal quantity or quality");
            p.Items[0]=null;
            var donation=new Order("donate","fixture");
            data[Outbox]=System.Text.Json.JsonSerializer.Serialize(new Transfer("refund-fixture",donation,
                new(){{"(O)335",2},{"(O)709",4}}));
            data[replyKey]="refund-fixture-";
            SyncTransfers();
            if(!TransferPending||p.Items.Any(i=>i?.ItemId is "335" or "709"))
                throw new Exception("Refund used one empty slot twice");
            p.Items[1]=null;
            SyncTransfers();SyncTransfers();
            if(TransferPending||p.Items.CountId("(O)335")!=2||p.Items.CountId("(O)709")!=4)
                throw new Exception("Deferred donation refund");

            data[fareKey]=System.Text.Json.JsonSerializer.Serialize(new Fare("fixture/1",11));
            // Receipt acknowledgement is sender+receipt identity, not a
            // gameplay order constrained to the current date or location.
            var receiptKey=Receipt+p.UniqueMultiplayerID;
            var receipt=new Expedition{Id="receipt-fixture"};
            data[receiptKey]=System.Text.Json.JsonSerializer.Serialize(receipt);
            var location=p.currentLocation;
            try
            {
                p.currentLocation=null;
                Execute(p,new Order("ack","",Item:"wrong",Day:Game1.Date.TotalDays-1));
                if(!data.ContainsKey(receiptKey))throw new Exception("Wrong receipt acknowledgement");
                Execute(p,new Order("ack","",Item:receipt.Id,Day:Game1.Date.TotalDays-1));
                Execute(p,new Order("ack","",Item:receipt.Id,Day:Game1.Date.TotalDays-1));
                if(data.ContainsKey(receiptKey))throw new Exception("Delayed receipt acknowledgement");
            }
            finally{p.currentLocation=location;data.Remove(receiptKey);}
            data[receiptKey]=System.Text.Json.JsonSerializer.Serialize(receipt);
            pendingReceiptAck.Value=receipt.Id;
            ProcessReceipts(true,false);
            ProcessReceipts(true,false);
            if(data.ContainsKey(receiptKey)||pendingReceiptAck.Value!="")
                throw new Exception("Lost acknowledgement retry");
            data[otherFareKey]=System.Text.Json.JsonSerializer.Serialize(new Fare("fixture/2",23));
            // A later navigator's accepted leg must not replace the returning
            // navigator's earlier unacknowledged fare.
            p.Stamina=100;data.Remove(PaidFare);
            PayPassage();PayPassage();
            if(p.Stamina!=89||data[PaidFare]!="fixture/1"||PendingFare(p.UniqueMultiplayerID+1)?.Energy!=23)
                throw new Exception("Pending voyage fare lost or applied twice");
        }
        finally
        {
            for(int n=0;n<inventory.Length;n++)p.Items[n]=inventory[n];
            p.Stamina=stamina;
            foreach(var (key,value) in saved)
                if(value==null)data.Remove(key);else data[key]=value;
        }
    }

    internal static void ClearTrawlFixture()
    {
        var trip=Trip;
        trip.Cargo.Clear();
        // Subsequent UI/manual shipping fixtures should not be seeded with
        // additional passive shipments on this same test day.
        foreach(int area in Enumerable.Range(0,Sea.Areas.Length))
            Game1.MasterPlayer.modData[Sea.Key+"shipNet/"+area]=Game1.Date.TotalDays.ToString();
        Publish(trip);
    }

    private static void VerifyWaters(Farmer p,string testDirectory)
    {
        foreach(var f in Rarity.All)
        {
            var water=Game1.getLocationFromName(f.Map);
            if(water==null || !Game1.locationData[f.Map].Fish.Any(x=>x.Id==f.ItemId)) throw new Exception("Missing "+f.Map);
            Game1.timeOfDay=f.Start;
            if(f.Map=="WitchSwamp")
            {
                if(f.Available) throw new Exception("Quest override");
                p.mailReceived.Add("henchmanGone");
            }
            p.fishingLevel.Value=9;
            if(f.Available) throw new Exception("Level 9");
            p.fishingLevel.Value=10;
            if(!f.Available) throw new Exception("Locked "+f.Map);
            int rolls=0;
            for(int x=0;x<water.Map.Layers[0].LayerWidth && rolls==0;x++)
                for(int y=0;y<water.Map.Layers[0].LayerHeight && rolls==0;y++)
                {
                    if(!water.isTileFishable(x,y)) continue;
                    for(int i=0;i<150;i++)
                    {
                        var fish=water.getFish(20,null,3,p,0,new Vector2(x,y));
                        if(fish?.ItemId==f.ItemId && fish.TryGetTempData<bool>("IsBossFish",out var boss) && boss) rolls++;
                    }
                    if(rolls==0) throw new Exception("No bites "+f.Map);
                }
            if(rolls==0) throw new Exception("No water "+f.Map);
            Game1.timeOfDay=f.End;
            if(f.Available) throw new Exception("End time");
            var bar=new BobberBar(f.ItemId,.8f,false,new(),null,true){scale=1,fadeIn=false,bobberPosition=340};
            var fight=new Encounter(bar,Rarity.Index(f.ItemId));
            int height=bar.bobberBarHeight;
            for(int t=1;t<=216;t++)
            {
                fight.Advance();
                if(f.Id=="MirageVeil")
                {
                    bar.distanceFromCatching=t<100?.3f:.6f;
                    if(fight.Copies!=(t<100?1:2)) throw new Exception("Copies");
                }

                if(f.Id=="Wickfin" && t==140 && bar.bobberBarHeight>=height) throw new Exception("Pulse");
            }
            if(bar.bobberBarHeight!=height) throw new Exception("Restore");
        }
        var results=new List<string>();
        void Quotes(string label)
        {
            foreach(var key in Enumerable.Range(0,17).Select(Sea.Id).Concat(new[]{"128","129","130","131","147","149","150","151","154","155","162","267","698","699","701","705","708","798","799","800","SmokedFish"}).Concat(Rarity.All.Select(r=>r.ItemId)))
            {
                var quotes=new List<string>();
                foreach(int grade in new[]{0,1,2,4})
                {
                    var obj=(StardewValley.Object)ItemRegistry.Create("(O)"+key,1,grade);
                    int sale=obj.sellToStorePrice(p.UniqueMultiplayerID);
                    int port=PortPrice(obj,p.UniqueMultiplayerID);
                    if(port!=(key!="SmokedFish"?sale*5/4:sale))
                        throw new Exception("Port price "+key);
                    if(key==Sea.Id(15)||key==Sea.Id(16))
                    {
                        int value=key==Sea.Id(15)?5000:6000;
                        int adjusted=value*(grade switch{1=>125,2=>150,4=>200,_=>100})/100;
                        adjusted=adjusted*(label switch{"Fisher"=>125,"Angler"=>150,_=>100})/100;
                        if(sale!=adjusted||port!=adjusted*5/4)throw new Exception($"Giant price {key} {label} {grade}: {sale}/{port}");
                    }
                    quotes.Add($"{sale}/{port}");
                }
                results.Add($"{label} {key} {string.Join(" ",quotes)}");
            }
        }
        Quotes("Base");
        p.professions.Add(6);
        Quotes("Fisher");
        p.professions.Add(8);
        Quotes("Angler");
        foreach(var fish in Rarity.All)
            results.Add(fish.Name+" "+string.Join(", ",new[]{0,1,2,4}.Select(q=>ItemRegistry.Create("(O)"+fish.ItemId,1,q).sellToStorePrice())));
        for(int attempt=0;attempt<12;attempt++)
        {
            var pike=new BobberBar(Rarity.All[1].ItemId,.8f,false,new(),null,true){scale=1,fadeIn=false};
            var encounter=new Encounter(pike,1);
            for(int i=0;i<85;i++) encounter.Advance();
            pike.bobberPosition=new float[]{10,150,265,267,395,523}[attempt%6];
            pike.bobberSpeed=0;
            var time=new GameTime(TimeSpan.Zero,TimeSpan.FromSeconds(1.0/60));
            int dir=pike.bobberPosition>266?-1:1;
            for(int i=0;i<18;i++){encounter.Advance();pike.update(time);}
            float start=pike.bobberPosition;
            for(int i=0;i<12;i++){encounter.Advance();pike.update(time);}
            float distance=(pike.bobberPosition-start)*dir;
            results.Add($"Dash {start:F0} -> {pike.bobberPosition:F0}, {distance:F0} pixels");
            if(distance<250 || distance>375) throw new Exception(results.Last());
        }
        File.WriteAllLines(Path.Combine(testDirectory,"measurements.txt"),results);
        Game1.timeOfDay=1100;
    }

    internal static void SetFarmRankFixture(int rank)=>Game1.MasterPlayer.modData[FarmRankKey]=rank.ToString();
    internal static void RefreshFarmRankFixture()=>RefreshConstructionUnlock();

    private readonly List<(string Id,int Frames)> lessons=new();
    partial void CheckCatalog(string json)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        var icons=new HashSet<int>();
        foreach(var entry in doc.RootElement.EnumerateArray())
        {
            int cell=entry.GetProperty("IconCell").GetInt32();
            if(cell<0||cell>=38||!icons.Add(cell)||entry.GetProperty("IconTexture").GetString()==null)
                throw new Exception("Bad journal icon "+cell);
            var frames=entry.GetProperty("Frames");
            foreach(var frame in frames.EnumerateArray())
                if(!frame.TryGetProperty("Scene",out var scene)||string.IsNullOrEmpty(scene.GetString()))throw new Exception("Missing scene");
            lessons.Add((entry.GetProperty("Id").GetString()!,frames.GetArrayLength()));
        }
    }
    partial void RegisterChecks()
    {
        string file=Path.Combine(Helper.DirectoryPath,"result.txt");
        if (!File.Exists(Path.Combine(Helper.DirectoryPath,"run-in-sandbox"))) return;
        if(File.Exists(Path.Combine(Helper.DirectoryPath,"crew-test"))){CheckCrew();return;}
        // The hidden farm drives its rod directly. Don't cast when someone clicks
        // in another window or uses a controller during a transition.
        Helper.Events.Input.ButtonPressed+=(_,input)=>{
            if(input.Button.IsUseToolButton())Helper.Input.Suppress(input.Button);
        };
        bool boot=false;
        int step=0,wait=0,baseCount=0,lesson=0,slide=0;
        FishingRod rod=null!;
        string caught="";
        int transitionTicks=0,expected=0,timeout=0,rareIndex=0;
        Vector2 cast=Vector2.Zero;
        Voyage? trip=null;
        string? capture=null;
        Helper.Events.GameLoop.UpdateTicked += (_,e)=>{
            try
            {
                if (!boot && e.Ticks>130 && Game1.activeClickableMenu is TitleMenu)
                {
                    boot=true;
                    Game1.game1.loadForNewGame(false);
                    Game1.saveOnNewDay=false;
                    Game1.player.eventsSeen.Add("60367");
                    Game1.player.currentLocation=Utility.getHomeOfFarmer(Game1.player);
                    Game1.player.Position=new Vector2(9,9)*64;
                    Game1.player.isInBed.Value=true;
                    Game1.player.Name="Tester";
                    Game1.player.farmName.Value="Ocean";
                    Game1.player.mailReceived.Add("button_tut_1");
                    Game1.player.mailReceived.Add("button_tut_2");
                    Game1.NewDay(0);
                    Game1.exitActiveMenu();
                    Game1.setGameMode(3);
                }
                if(step==50&&e.IsMultipleOf(60)){
                    File.WriteAllText(file,$"Checking {Game1.activeClickableMenu} {Game1.dayOfMonth} {Game1.fadeToBlack} {Game1.newDay} {Game1.endOfNightMenus.Count}");
                    if(Game1.activeClickableMenu is LevelUpMenu or DialogueBox)Game1.activeClickableMenu.exitThisMenu();
                }
                if (!boot || !Context.IsWorldReady || e.Ticks<260 || Game1.fadeToBlack || Game1.locationRequest!=null || capture!=null) return;
                Game1.saveOnNewDay=false;
                if(step==0)
                {
                    if(File.Exists(Path.Combine(Helper.DirectoryPath,"check-port")))
                    {
                        Game1.netWorldState.Value.GetWeatherForLocation("Default").IsRaining=true;
                        Game1.ApplyWeatherForNewDay();
                        Game1.timeOfDay=1030;
                    }
                    Game1.warpFarmer("Beach",43,35,1);wait=55;step++;return;
                }
                if (wait-->0) return;
                if(step==1&&File.Exists(Path.Combine(Helper.DirectoryPath,"verify-notes")))
                {
                    if(lessons.Count!=38)throw new Exception("Catalog size "+lessons.Count);
                    Game1.player.fishingLevel.Value=10;
                    Game1.player.experiencePoints[1]=87500;
                    foreach(var entry in lessons)this.journal!.DiscoverFieldNote("Fishing",entry.Id);
                    Game1.activeClickableMenu=new GameMenu(GameMenu.skillsTab);
                    step=305;wait=6;return;
                }
                if(step==307)
                {
                    if(capture!=null||!File.Exists(Path.Combine(Helper.DirectoryPath,"Careers.png")))
                        throw new Exception("Career panel capture did not complete");
                    File.WriteAllText(file,"PASS career panel capture");
                    Game1.game1.Exit();return;
                }
                if(step==305&&File.Exists(Path.Combine(Helper.DirectoryPath,"capture-careers")))
                {
                    var menu=((GameMenu)Game1.activeClickableMenu).GetCurrentPage();
                    Helper.Reflection.GetMethod(menu,"Select").Invoke(3,(int?)15);
                    capture="Careers";step=307;wait=6;return;
                }
                if(step==305||step==306)
                {
                    var book=((GameMenu)Game1.activeClickableMenu).GetCurrentPage();
                    void Key(Microsoft.Xna.Framework.Input.Keys k)=>book.receiveKeyPress(k);
                    if(step==305)
                    {
                        for(int r=0;r<3;r++)Key(Microsoft.Xna.Framework.Input.Keys.Down);
                        Key(Microsoft.Xna.Framework.Input.Keys.Enter);
                        Key(Microsoft.Xna.Framework.Input.Keys.N);
                        for(int i=0;i<lessons.Count;i++)Key(Microsoft.Xna.Framework.Input.Keys.Up);
                        step=306;
                    }
                    else if(++slide==lessons[lesson].Frames)
                    {
                        if(++lesson==lessons.Count)
                        {
                            File.WriteAllText(file,$"PASS {lesson} notes, {lessons.Sum(l=>l.Frames)} frames");
                            Game1.game1.Exit();return;
                        }
                        Key(Microsoft.Xna.Framework.Input.Keys.Down);slide=0;
                    }
                    else Key(Microsoft.Xna.Framework.Input.Keys.Right);
                    if(Helper.Reflection.GetField<int>(book,"noteIndex").GetValue()!=lesson||
                       Helper.Reflection.GetField<int>(book,"frame").GetValue()!=slide)
                        throw new Exception($"Wrong page {lesson} or frame {slide}");
                    capture=$"Note-{lesson:00}-{slide}-{lessons[lesson].Id}";wait=3;return;
                }
                if(step==1&&File.Exists(Path.Combine(Helper.DirectoryPath,"check-mail")))
                {
                    File.WriteAllLines(Path.Combine(Helper.DirectoryPath,"vanilla.tsv"),
                        Game1.content.Load<Dictionary<string,string>>("Data/Fish")
                        .Where(x=>int.TryParse(x.Key,out int vanillaId)&&Game1.objectData.ContainsKey(x.Key))
                        .Select(x=>$"{Game1.objectData[x.Key].Price} {x.Value.Split('/')[1]} {Game1.objectData[x.Key].Name}"));
                    if(!Game1.soundBank.Exists(OffshoreTheme))throw new Exception("No offshore cue");
                    Game1.player.fishingLevel.Value=9;
                    DeliverFishingMail();
                    if(Game1.mailbox.Any(FishingLetters.ContainsKey))throw new Exception("Early letter");
                    Game1.player.fishingLevel.Value=10;
                    step=150;
                }
                if(step==1&&Game1.player.fishingLevel.Value!=10)
                {
                    Game1.player.fishingLevel.Value=10;
                    Game1.player.experiencePoints[1]=15000;
                    Game1.player.addItemToInventoryBool(ItemRegistry.Create("(O)388",42));
                    RefreshConstructionUnlock();
                    OfferDelivery();Game1.setMousePosition(8,8);
                    capture="Build";step=101;wait=5;return;
                }
                if(step==101)
                {
                    Game1.exitActiveMenu();
                    Game1.player.Items.ReduceId("(O)388",42);
                    step=1;
                }
                if (step==1)
                {
                    Game1.player.fishingLevel.Value=10;
                    Game1.player.miningLevel.Value=10;
                    Game1.player.foragingLevel.Value=10;
                    Game1.player.farmingLevel.Value=10;
                    Game1.player.combatLevel.Value=10;
                    for(int i=0;i<5;i++) Game1.player.experiencePoints[i]=15000;
                    int xp=15000;
                    for(int i=11;i<=20;i++)
                    {
                        xp+=5000+500*(i-11);
                        Game1.player.experiencePoints[1]=xp-1;
                        if(api.GetLevel("Fishing")!=i-1) throw new Exception("Before "+i);
                        Game1.player.experiencePoints[1]=xp;
                        if(api.GetLevel("Fishing")!=i) throw new Exception("At "+i);
                    }
                    if (Game1.getLocationFromName(Boat)==null) throw new Exception("No boat");
                    rod=new FishingRod(3);
                    Game1.player.Items[0]=rod;
                    Game1.player.CurrentToolIndex=0;
                    rod.attachments[0]=(StardewValley.Object)ItemRegistry.Create("(O)DeluxeBait",10);
                    rod.attachments[1]=(StardewValley.Object)ItemRegistry.Create("(O)695");
                    if(!ClearBerth(Game1.currentLocation) || !Near(Gangway)) throw new Exception("Pier layout");
                    var obstacle=new Vector2(Berth.X+3,Berth.Y+5);
                    Game1.currentLocation.objects.Add(obstacle,(StardewValley.Object)ItemRegistry.Create("(O)388"));
                    if(ClearBerth(Game1.currentLocation)) throw new Exception("Berth overlap");
                    Game1.currentLocation.objects.Remove(obstacle);
                    CheckOldPlan();
                    CheckPausedWork();
                    void Deliver(string answer="Yes")
                    {
                        UsePier();
                        if(Game1.activeClickableMenu is not BuildMenu prompt) throw new Exception("No delivery prompt");
                        if(answer=="Yes")prompt.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
                        prompt.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.A);
                    }
                    var inventory=Game1.player.Items;
                    Game1.player.experiencePoints[1]=15000;
                    Game1.player.addItemToInventoryBool(ItemRegistry.Create("(O)388",42));
                    Deliver("No");
                    if(inventory.CountId("(O)388")!=42 || Started) throw new Exception("Cancelled");
                    Deliver();
                    if(!Game1.player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin.build"))throw new Exception("Partial delivery note");
                    if(Pending||OldContract||ReadBuild("parts/0/(O)388")!=42||inventory.CountId("(O)388")!=0)
                        throw new Exception("Partial delivery");
                    Game1.player.Money=101000;
                    SupplyStage(0);
                    Deliver();
                    OfferDelivery();capture="CabinOrder";step=511;wait=6;return;
                }
                if(step==511)
                {
                    Game1.exitActiveMenu();
                    for(int i=1;i<Steps.Length;i++)
                    {
                        if(Stage!=0||DeliveryStage!=i||!Pending||LaunchDay()>=0)
                            throw new Exception("Prepayment order");
                        SupplyStage(i);
                        UsePier();
                        var menu=Game1.activeClickableMenu as BuildMenu??throw new Exception("Expected build menu");
                        menu.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Right);
                        menu.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Enter);
                    }
                    if(Game1.player.Money!=1000||CanFund(3)||LaunchDay()!=Game1.Date.TotalDays+10)
                        throw new Exception("Construction budget or date");
                    OfferDelivery();capture="LaunchDate";step=512;wait=6;return;
                }
                if(step==512)
                {
                    Game1.exitActiveMenu();
                    CheckSchedule();
                    if(File.Exists(Path.Combine(Helper.DirectoryPath,"check-port")))
                    {
                        if(!Game1.IsRainingHere())throw new Exception("Expected a rainy pier");
                    }
                    Game1.setMousePosition(10,10);
                    capture="PierView";step=516;wait=10;return;
                }
                if(step==516)
                {
                    if(Game1.currentLocation.Name!="Beach")throw new Exception("Missing Beach scene");
                    var localPlayer=Game1.player;
                    localPlayer.fishingLevel.Value=0;
                    localPlayer.experiencePoints[1]=0;
                    localPlayer.Items[0]=null;
                    UsePier();
                    step=401;wait=30;return;
                }
                if(step==401)
                {
                    var localPlayer=Game1.player;
                    if(Game1.currentLocation.Name!=Boat||Active.Value==null){wait=10;return;}
                    trip=Active.Value;
                    if(!OnShip(localPlayer)||!RouteUnlocked(0)||Game1.activeClickableMenu!=null)
                        throw new Exception("Completed boat walk-on access");
                    WelcomeAboard();
                    if(!localPlayer.modData.ContainsKey(WelcomeKey))throw new Exception("Missing launch");
                    long expiry=welcomeEnds.Value;
                    WelcomeAboard();
                    if(expiry<=0||welcomeEnds.Value!=expiry)throw new Exception("Missing or repeated christening");
                    CheckPortSound();
                    capture="DockedDeck";step=402;wait=7;return;
                }
                if(step==402)
                {
                    if(dockBackdropWarning)throw new Exception("Native beach backdrop failed");
                    if(File.Exists(Path.Combine(Helper.DirectoryPath,"check-port")))
                    {
                        if(!Game1.IsRainingHere())throw new Exception("Expected a rainy deck");
                        File.WriteAllText(file,"PASS docked rain, deck music and native Beach backdrop");
                        Game1.game1.Exit();return;
                    }
                    var localPlayer=Game1.player;
                    localPlayer.Items[0]=rod;
                    localPlayer.fishingLevel.Value=10;
                    localPlayer.experiencePoints[1]=40000;
                    RefreshConstructionUnlock();
                    Game1.activeClickableMenu=trip;
                    Game1.player.Money=50000;
                    Game1.player.experiencePoints[1]=40000;
                    if(Game1.player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin.giant"))
                        throw new Exception("Premature discovery");
                    trip!.PreviewFitting();
                    capture="Fitting";wait=4;step=102;return;
                }
                if(step==102)
                {
                    step=1;
                    foreach(var s in Sea.Parts[1].Materials)Game1.player.Items.ReduceId(s.Key,s.Count);
                    trip!.OpenChart();
                    trip.Check(rod);
                    trip.ToggleMotion();
                    if(!SteadyDeck||Pitch!=0||Rise!=0||DeckLift!=0||Heave!=0)throw new Exception("Motion off");
                    trip.ToggleMotion();
                    if(SteadyDeck||Math.Abs(Pitch)>.02||Math.Abs(Rise)>10)throw new Exception("Motion low");
                    if(Game1.activeClickableMenu==trip)Game1.exitActiveMenu();
                    step=103;wait=5;return;
                }
                if(step==103)
                {
                    if(Game1.currentLocation?.Name!=Boat||!Context.IsPlayerFree)return;
                    trip!.OpenDeck();step=1;
                }
                if (++timeout>2000) throw new Exception("Timeout "+step+" "+Game1.currentLocation.Name+" "+Game1.activeClickableMenu);
                if(step<=7) { capture=trip!.Screen(step++);wait=5;return; }
                if(step==8){Game1.setMousePosition(12,12);trip!.CheckLures();capture="Lures";step=123;wait=5;return;}
                if(step==123){trip!.CheckTank(0);capture="Young";wait=5;step=121;return;}
                if(step==121){trip!.CheckTank(1);capture="Pairs";wait=5;step=122;return;}
                if(step==122){trip!.CheckTank(2);capture=trip!.Screen(8);step=108;wait=5;return;}
                if(step==108){trip!.PreviewShoal(false);capture=trip.CheckDrag(true);step=109;wait=5;return;}
                if(step==109){trip!.ClickSonar();capture="Target";step=509;wait=5;return;}
                if(step==509){trip!.PreviewShoal(true);capture=trip.CheckDrag(false);step=110;wait=5;return;}
                if(step==110){trip!.PreviewBasic(true);capture="Basic";step=510;wait=5;return;}
                if(step==510){trip!.PreviewBasic(false);step=110;}
                if(step==110&&File.Exists(Path.Combine(Helper.DirectoryPath,"capture-lessons")))
                {
                    trip!.NetPreview(true);
                    capture="NetPreview";step=515;wait=5;return;
                }
                if(step==515){trip!.NetPreview(false);step=200;}
                if(step>=200)
                {
                    Game1.setMousePosition(8,8);
                    capture=trip!.LessonSetup(step++-200);
                    wait=5;
                    if(capture==null){File.WriteAllText(file,"PASS lesson captures");Game1.game1.Exit();}
                    return;
                }
                if(step==110)step=8;
                var player=Game1.player;
                var location=Game1.currentLocation;
                // A warp, fade or dialogue can finish between ticks. Allow up to
                // two seconds for the native movement lock, then assert as before.
                if(step is 111 or 114 or 117 && (!Context.IsPlayerFree||!player.CanMove)&&transitionTicks++<120)return;
                transitionTicks=0;
                switch(step)
                {
                    case 8: trip!.Launch();step=111;wait=30;break;
                    case 111:
                        if(!Context.IsPlayerFree||!player.CanMove)throw new Exception($"Deck arrival locked {location.Name} free={Context.IsPlayerFree} canMove={player.CanMove} menu={Game1.activeClickableMenu} tool={player.UsingTool} freeze={player.freezePause} event={Game1.eventUp} cast={rod.isTimingCast} fish={rod.isFishing} hit={rod.hit} tool={player.CurrentTool}");
                        trip!.PromptReturn();
                        step=112;wait=45;break;
                    case 112:
                        if(Game1.activeClickableMenu is not DialogueBox confirm)throw new Exception("Missing return question");
                        confirm.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
                        step=113;wait=40;break;
                    case 113:
                        if(Game1.activeClickableMenu!=trip)throw new Exception("Cancel did not reopen ship menu");
                        trip!.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
                        step=114;wait=5;break;
                    case 114:
                        if(!Context.IsPlayerFree||!player.CanMove||Game1.dialogueUp||Game1.activeClickableMenu!=null||location.Name!=Boat)
                            throw new Exception($"Cancel return locked controls free={Context.IsPlayerFree} move={player.CanMove} dialogue={Game1.dialogueUp} menu={Game1.activeClickableMenu}");
                        step=9;break;
                    case 9:
                        if(location.Name!=Boat || !location.isTileFishable(24,24) || location.isTileFishable(24,19)
                            || location.isTilePassable(new Vector2(24,20)) || !location.isTilePassable(new Vector2(24,18)))
                            throw new Exception("Map or water failed "+location.Name);
                        // A foreground tile here cuts through side casts and bypasses hull lighting.
                        for(int x=17;x<31;x++)
                        for(int y=13;y<22;y++)
                        {
                            var block=location.Map.GetLayer("Buildings").Tiles[x,y];
                            if(location.Map.GetLayer("Front").Tiles[x,y]!=null || (block!=null && block.TileIndex!=27))
                                throw new Exception($"Opaque boat tile at {x},{y}");
                        }
                        foreach(int row in new[]{15,19})
                        for(int x=row==15?22:18;x<=27;x++)
                        {
                            var rail=new Vector2(x,row);
                            var inside=new Vector2(x,row==15?16:18);
                            if(location.isTilePassable(rail) || location.isTileFishable(x,row)
                                || !location.isTilePassable(inside)
                                || location.Map.GetLayer("Front").Tiles[x,row]!=null)
                                throw new Exception($"Rail map failed at {rail}");
                            var feet=player.GetBoundingBox();
                            feet.X=x*64+8;
                            feet.Y=row*64+8;
                            if(!location.isCollidingPosition(feet,Game1.viewport,true,0,false,player))
                                throw new Exception($"Farmer can enter rail at {rail}");
                        }
                        player.caughtFish("(O)145",10,false,1);
                        player.faceDirection(2);
                        rod.beginUsing(location,0,0,player);
                        rod.isTimingCast=false;
                        rod.bobber.Set(new Vector2(24,24)*64);
                        rod.DoFunction(location,0,0,0,player);
                        if(!rod.isFishing) throw new Exception("Cast failed");
                        trip=Active.Value??throw new Exception("Missing active offshore voyage");
                        if(player.CurrentTool!=rod)throw new Exception("Drift rod not equipped");
                        Game1.hudMessages.Clear();
                        trip.VerifyDrift(rod);
                        trip.ShowDrift(rod,-1);
                        capture="West";step=130;break;
                    case 130:
                        trip!.ShowDrift(rod,1);
                        capture="East";step=131;break;
                    case 131:
                        trip!.ShowDrift(rod,0);
                        capture="Centered";step=132;break;
                    case 132:
                        trip!.EndDriftCheck(rod);
                        rod.isNibbling=true;
                        rod.fishingNibbleAccumulator=20;
                        rod.DoFunction(location,0,0,0,player);
                        step=10;break;
                    case 10:
                        if(Game1.activeClickableMenu is not BobberBar bar) return;
                        caught=bar.whichFish;
                        if(!FishingPools.Areas[2].Any(f=>f.Active&&f.ItemId==caught)&&caught!=Sea.Id(10))throw new Exception("Wrong fish "+caught);
                        baseCount=player.Items.CountId("(O)"+caught);
                        step++;wait=28;break;
                    case 11:
                        var native=(BobberBar)Game1.activeClickableMenu;
                        if(native.bobberBarHeight!=200) throw new Exception("Bar "+native.bobberBarHeight);
                        File.WriteAllText(Path.Combine(Helper.DirectoryPath,"music.txt"),$"{location.GetLocationSpecificMusic()} {Game1.getMusicTrackName()} {Game1.currentSong?.Name} {Game1.currentSong?.IsPlaying}");
                        if(location.GetLocationSpecificMusic()!=OffshoreTheme||!Game1.soundBank.Exists(OffshoreTheme)||
                            Game1.getMusicTrackName(StardewValley.GameData.MusicContext.SubLocation)!=OffshoreTheme||loop==null)throw new Exception("Deck theme");
                        OffshoreFight.Verify();
                        trip!.CheckReelRate(native);
                        capture="Native";step=160;wait=5;break;
                    case 160: case 161: case 162:
                        trip!.StageHazard(step-160);
                        capture=new[]{"Mine","Jelly","Vortex"}[step-160];step++;wait=6;break;
                    case 163:
                        if(!File.Exists(Path.Combine(Helper.DirectoryPath,"test-mine"))){step=12;break;}
                        trip!.StageHazard(0);step=164;timeout=0;break;
                    case 164:
                        // The shared frame counter above already advances once per tick.
                        if(timeout>200)throw new Exception("Mine did not end fight");
                        if(Game1.activeClickableMenu is BobberBar mined)
                        {
                            mined.bobberBarPos=204;mined.bobberBarSpeed=0;
                            if(timeout>60&&!mined.fadeOut)throw new Exception("Mine fuse failed to detonate under continuous contact");
                            if(mined.fadeOut&&mined.distanceFromCatching>=0)throw new Exception("Not a mine loss");
                            return;
                        }
                        if(rod.fishCaught||player.Items.CountId("(O)"+caught)!=baseCount||rod.GetBait()?.Stack!=9)
                            throw new Exception("Mine loot or bait");
                        File.WriteAllText(file,"PASS mine escape, no fish, one bait");Game1.game1.Exit();break;
                    case 12:
                        var end=(BobberBar)Game1.activeClickableMenu;
                        end.distanceFromCatching=1.01f;
                        step++;break;
                    case 13:
                        if(!rod.fishCaught) return;
                        if(caught.StartsWith("NsTut.DeepWaters_")&&!player.modData.ContainsKey(Sea.Key+"seen"+caught.Split('_').Last())) throw new Exception("No field record");
                        rod.doneHoldingFish(player);step++;wait=30;break;
                    case 14:
                        if(player.Items.CountId("(O)"+caught)!=baseCount+1 || rod.GetBait()?.Stack!=9)
                            throw new Exception("Inventory or bait "+rod.GetBait()?.Stack+" count="+player.Items.CountId("(O)"+caught));
                        player.Position=new Vector2(19,18)*64;
                        player.faceDirection(0);
                        if(!location.isTilePassable(player.Tile) || !Wheelhouse.Contains(player.GetGrabTile().ToPoint()))
                            throw new Exception("Cabin inaccessible");
                        UseCabin();
                        step=40;wait=35;break;
                    case 40:
                        if(location.Name!=Cabin||!location.isTilePassable(player.Tile))throw new Exception("Cabin warp "+location.Name);
                        File.AppendAllText(Path.Combine(Helper.DirectoryPath,"music.txt"),$"\nCabin {Game1.getMusicTrackName()} {Game1.currentSong?.Name} {Game1.currentSong?.IsPlaying}");
                        capture="Room";step++;wait=8;break;
                    case 41:
                        if(location is not StardewValley.Locations.DecoratableLocation||Bins(location).Single()!=new Rectangle(11,7,2,1))
                            throw new Exception("Native interior or ship bin missing");
                        // Recreate the tagged station from 0.8.2 and run the upgrade twice.
                        var oldTile=new Vector2(11,7);
                        location.furniture.Remove(location.furniture.Single(f=>f.ItemId==BinId));
                        var oldChest=new StardewValley.Objects.Chest(true,oldTile);
                        oldChest.modData[Station]="hold";
                        location.objects.Add(oldTile,oldChest);
                        Furnish(location);
                        Furnish(location);
                        if(location.objects.ContainsKey(oldTile)||Bins(location).Single().Location!=oldTile.ToPoint())
                            throw new Exception("Ship bin migration");
                        player.setTileLocation(new Vector2(4,5));
                        if(!location.LowPriorityLeftClick(5*64+32,5*64+32,player))throw new Exception("Chair pickup");
                        step=61;wait=85;break;
                    case 61:
                        var chair=player.Items.OfType<StardewValley.Objects.Furniture>().Single(f=>f.ItemId=="0");
                        if(location.furniture.Count(f=>f.ItemId=="0")!=1)throw new Exception("Chair respawn");
                        if(!chair.placementAction(location,5*64,8*64,player))throw new Exception("Chair placement");
                        player.Items[player.Items.ToList().IndexOf(chair)]=null;
                        player.CurrentToolIndex=0;
                        var exit=location.isCollidingWithWarp(new Rectangle(7*64+8,12*64-25,48,30),player)??throw new Exception("Cabin threshold");
                        player.warpFarmer(exit,2);
                        step++;wait=50;break;
                    case 62:
                        if(location.Name!=Boat)throw new Exception("Exit mat "+location.Name);
                        UseCabin();step++;wait=50;break;
                    case 63:
                        if(location.Name!=Cabin||location.furniture.Count(f=>f.ItemId=="0")!=2||
                            !location.furniture.Any(f=>f.ItemId=="0"&&f.TileLocation==new Vector2(5,8)))throw new Exception("Chair on re-entry");
                        player.setTileLocation(new Vector2(10,7));
                        if(!location.LowPriorityLeftClick(11*64+32,7*64+32,player))throw new Exception("Bin pickup");
                        step=64;wait=80;break;
                    case 64:
                        var bin=player.Items.OfType<StardewValley.Objects.Furniture>().Single(f=>f.ItemId==BinId);
                        var home=Game1.getLocationFromName("FarmHouse");
                        Furnish(location);
                        if(Bins(location).Any()||AtBin(player)||bin.canBePlacedHere(home,new Vector2(4,6))||
                            bin.placementAction(home,4*64,6*64,player))throw new Exception("Bin restriction");
                        if(!bin.canBePlacedHere(location,new Vector2(9,9))||!bin.placementAction(location,9*64,9*64,player))
                            throw new Exception("Bin placement");
                        player.Items[player.Items.ToList().IndexOf(bin)]=null;
                        player.CurrentToolIndex=0;
                        if(AtBin(player))throw new Exception("Old bin spot");
                        player.setTileLocation(new Vector2(10,8));
                        step=41;
                        Interact(Bins(location).Single());
                        if(Game1.activeClickableMenu is not ShipBinMenu binMenu)throw new Exception("Hold");
                        int testSlot=player.Items.ToList().FindIndex(i=>i?.ItemId==caught);
                        var click=binMenu.Slot(testSlot);
                        binMenu.receiveLeftClick(click.X,click.Y);
                        if(Trip.Cargo.Count!=1||player.Items[testSlot]!=null)throw new Exception("Grid shipment");
                        var empty=Enumerable.Range(0,player.Items.Count).Where(i=>player.Items[i]==null).ToArray();
                        foreach(int cell in empty)player.Items[cell]=ItemRegistry.Create("(O)388",999);
                        var blocked=binMenu.Stored(0);
                        binMenu.receiveLeftClick(blocked.X,blocked.Y);
                        if(Trip.Cargo.Count!=1)throw new Exception("Full backpack lost shipment");
                        foreach(int cell in empty)player.Items[cell]=null;
                        player.MaxItems=36;
                        while(player.Items.Count<36)player.Items.Add(null);
                        foreach(int sample in new[]{4,3,12,13,14})
                        {
                            var stack=ItemRegistry.Create("(O)"+Sea.Id(sample),3,2);
                            if(!player.addItemToInventoryBool(stack))throw new Exception("Sample backpack");
                            int cell=player.Items.ToList().FindIndex(it=>it?.ItemId==Sea.Id(sample)&&it.Quality==2);
                            var pt=binMenu.Slot(cell);
                            binMenu.receiveLeftClick(pt.X,pt.Y);
                        }
                        if(Trip.Cargo.Count!=6)throw new Exception("Multiple shipments");
                        capture="Hold";step++;wait=8;break;
                    case 42:
                        var shipping=(ShipBinMenu)Game1.activeClickableMenu;
                        shipping.receiveRightClick(shipping.Stored(2).X,shipping.Stored(2).Y);
                        if(Trip.Cargo[2].Count!=2||!player.Items.Any(it=>it?.ItemId==Sea.Id(3)&&it.Quality==2&&it.Stack==1))
                            throw new Exception("Partial withdrawal");
                        shipping.receiveScrollWheelAction(-1);
                        shipping.receiveLeftClick(shipping.Stored(0).X,shipping.Stored(0).Y);
                        if(Trip.Cargo.Count!=6)throw new Exception("Scroll offset");
                        shipping.receiveScrollWheelAction(1);
                        for(int n=0;n<7;n++)shipping.receiveLeftClick(shipping.Stored(0).X,shipping.Stored(0).Y);
                        if(!player.Items.Any(it=>it?.ItemId==Sea.Id(3)&&it.Quality==2&&it.Stack==3))throw new Exception("Stack restore");
                        if(Trip.Cargo.Count!=0||player.Items.CountId("(O)"+caught)!=baseCount+1)throw new Exception($"Withdraw {caught} count={player.Items.CountId("(O)"+caught)} expected={baseCount+1} cargo={Trip.Cargo.Count}");
                        Game1.exitActiveMenu();
                        int slot=player.Items.ToList().FindIndex(i=>i?.ItemId==caught);
                        var item=(StardewValley.Object)player.Items[slot];
                        expected=player.Money+item.Stack*PortPrice(item,player.UniqueMultiplayerID);
                        Send("deposit",slot,item.QualifiedItemId,item.Quality,item.Stack);
                        Send("deposit",slot,item.QualifiedItemId,item.Quality,item.Stack);
                        if(Trip.Cargo.Count!=1||player.Items[slot]!=null||Trip.Cargo[0].Price*item.Stack!=expected-player.Money)throw new Exception("Hold deposit");
                        player.setTileLocation(new Vector2(4,6));
                        Interact(Bunk);
                        if(!location.furniture.OfType<StardewValley.Objects.BedFurniture>().Any()||location.lastQuestionKey!="Sleep")throw new Exception("Sleep");
                        Game1.exitActiveMenu();
                        Game1.dialogueUp=false;
                        player.CanMove=true;
                        Game1.saveOnNewDay=false;
                        Game1.player.newLevels.Clear();Game1.endOfNightMenus.Clear();File.WriteAllText(file,"Sleeping");
                        location.answerDialogueAction("Sleep_Yes",Array.Empty<string>());
                        step=50;wait=80;break;
                    case 50:
                        // The calendar can roll over before DayStarted replaces
                        // the prior day's Voyage and processes livewell stock.
                        if(Game1.Date.TotalDays==Trip.Started||Active.Value==null||Active.Value==trip||Game1.locationRequest!=null||!Context.IsPlayerFree)
                        {
                            if(e.IsMultipleOf(60))File.WriteAllText(file,$"Wake {location.Name} {Game1.Date.TotalDays} {Game1.activeClickableMenu} {Context.IsPlayerFree} {Game1.timeOfDay}");
                            return;
                        }
                        if(player.modData[Sea.Key+"nights"]!="2")throw new Exception($"Livewell overnight: expected 2, got {player.modData[Sea.Key+"nights"]}, morning={Shared("wellMorning")}, day={Game1.stats.DaysPlayed}, pair={Shared("pair")}, specialty={Shared("specialty")}, aboard={OnShip(player)}, region={Trip.Area}");
                        if(Bins(location).Single()!=new Rectangle(9,9,2,1)||location.Name!=Cabin||Trip.Cargo.Count!=1||Game1.Date.TotalDays<=Trip.Started||Active.Value==null)
                            throw new Exception($"Overnight {location.Name} {Trip.Cargo.Count} {Game1.Date.TotalDays} {Trip.Started} {Game1.activeClickableMenu} {Context.IsPlayerFree}");
                        if(location.furniture.Count(f=>f.ItemId=="0")!=2||!location.furniture.Any(f=>f.ItemId=="0"&&f.TileLocation==new Vector2(5,8)))throw new Exception("Chair overnight");
                        trip=Active.Value;
                        expected=player.Money+Trip.Cargo.Sum(l=>l.Count*l.Price);
                        player.setTileLocation(new Vector2(7,7));
                        Interact(Helm);
                        if(Game1.activeClickableMenu!=trip)throw new Exception("Helm");
                        trip.PromptReturn();
                        step=115;wait=45;break;
                    case 115:
                        if(Game1.activeClickableMenu is not DialogueBox cabinQuestion)throw new Exception("Cabin return question");
                        cabinQuestion.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.N);
                        step=116;wait=40;break;
                    case 116:
                        if(Game1.activeClickableMenu!=trip)throw new Exception("Cabin ship menu");
                        trip!.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.B);
                        step=117;wait=5;break;
                    case 117:
                        if(!player.CanMove||!Context.IsPlayerFree||Game1.dialogueUp||location.Name!=Cabin)
                            throw new Exception("Cabin cancel locked controls");
                        Interact(Helm);
                        trip!.ChartTrip(1,1);
                        step=65;wait=45;break;
                    case 65:
                        if(location.Name!=Boat||Trip.Area!=1)throw new Exception("Cabin crossing");
                        // The overnight stop reset the regional net. Account for
                        // the new reef haul independently of the shipping ledger.
                        var reef=TrawlHaul.Select(Sea.Chart((long)Game1.uniqueIDForThisGame,(int)Game1.stats.DaysPlayed)[1],
                            Sea.Limit(Level(player),true),Game1.currentSeason,Game1.timeOfDay,Game1.isRaining,false)
                            ??throw new Exception("Missing new-day reef catch");
                        expected+=reef.Count*PortPrice((StardewValley.Object)reef.Stack(),player.UniqueMultiplayerID);
                        if(Trip.TrawlDay!=Game1.Date.TotalDays||player.Money+Trip.Cargo.Sum(l=>l.Price*l.Count)!=expected)
                            throw new Exception("New-day net did not reach ship bin");
                        trip!.PromptReturn();
                        step=118;wait=45;break;
                    case 118:
                        if(Game1.activeClickableMenu is not DialogueBox yesQuestion)throw new Exception("Port question");
                        var completed=Trip;
                        yesQuestion.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Y);
                        if(Trip.Area!=-1||Trip.Crew.Count!=1||!OnShip(player))throw new Exception("Port confirmation");
                        Settle(completed);
                        step=43;wait=95;break;
                    case 43:
                        if(player.Money!=expected||Trip.Area!=-1||Trip.Crew.Count!=1||Game1.activeClickableMenu is not Ledger)
                            throw new Exception($"Return {player.Money}/{expected} {location.Name} {Game1.activeClickableMenu} free={Context.IsPlayerFree} tool={player.UsingTool} move={player.CanMove} dialogue={Game1.dialogueUp} crew={Trip.Crew.Count}");
                        if(player.modData[Sea.Key+"pair"]!="0"||player.modData[Sea.Key+"nights"]!="2")throw new Exception("Livewell sold");
                        capture="Report";step++;wait=8;break;
                    case 44:
                        Game1.activeClickableMenu.exitThisMenu();
                        step=125;wait=30;break;
                    case 125:
                        foreach(string key in new[]{"chart","area0","area1","area2","area3","area4","bin","gear","guide","giant","wreck","sale","log","wake"})
                            if(!player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin."+key))throw new Exception("No lesson "+key);
                        if(!player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin.lure"))throw new Exception("Fishing notes missing");
                        Game1.activeClickableMenu=new GameMenu(GameMenu.skillsTab);
                        step=126;wait=8;break;
                    case 126:
                        var journal=((GameMenu)Game1.activeClickableMenu).GetCurrentPage();
                        for(int row=0;row<3;row++)journal.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Down);
                        foreach(var key in new[]{Microsoft.Xna.Framework.Input.Keys.Enter,Microsoft.Xna.Framework.Input.Keys.N})
                            journal.receiveKeyPress(key);
                        if(!player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin.current"))throw new Exception("Current note missing");
                        capture="CurrentNote";step=133;wait=6;break;
                    case 133:
                        ((GameMenu)Game1.activeClickableMenu).GetCurrentPage().receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Down);
                        capture="Notes";step=127;wait=6;break;
                    case 127:
                        ((GameMenu)Game1.activeClickableMenu).GetCurrentPage().receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Down);
                        capture="Predators";step=128;wait=6;break;
                    case 128:
                        Game1.exitActiveMenu();
                        CheckPortSound();
                        if(!OnShip(player)||Trip.Area>=0||location.Name!=Boat)throw new Exception("Returned ship was not a live port lobby");
                        player.setTileLocation(DeckGangway.ToVector2());
                        player.faceDirection(3);player.movementDirections.Clear();player.movementDirections.Add(3);
                        TryWalkGangway();
                        step=15;wait=40;break;
                    case 15:
                        if(location.Name!="Beach" || !Near(Gangway) || !Built) throw new Exception("Return failed");
                        File.AppendAllText(Path.Combine(Helper.DirectoryPath,"music.txt"),$"\nBeach {Game1.getMusicTrackName()} {Game1.currentSong?.Name} {Game1.currentSong?.IsPlaying}");
                        player.experiencePoints[1]=15000;
                        player.fishingLevel.Value=10;
                        player.mailReceived.Add("ccVault");
                        VerifyDeferredReceipts(player);
                        VerifyWaters(player,Helper.DirectoryPath);
                        step=150;break;
                    case 150:
                        Game1.exitActiveMenu();
                        step=151;wait=35;break;
                    case 151: {
                        if(File.Exists(Path.Combine(Helper.DirectoryPath,"check-mail")))
                        {
                            DeliverFishingMail();
                            if(rareIndex>0&&Game1.mailbox.Any(FishingLetters.ContainsKey))throw new Exception("Premature or repeat letter");
                            if(rareIndex==1)player.mailReceived.Add("ccVault");
                            if(rareIndex==2)player.mailReceived.Add("henchmanGone");
                            if(rareIndex==3){File.WriteAllText(file,"PASS letters");Game1.game1.Exit();return;}
                        }
                        if(rareIndex==3){rareIndex=0;step=16;break;}
                        int letterIndex=new[]{1,0,2}[rareIndex];
                        var key=new[]{DesertLetter,WoodsLetter,SwampLetter}[letterIndex];
                        DeliverFishingMail();
                        DeliverFishingMail();
                        if(Game1.mailbox.Count(FishingLetters.ContainsKey)!=1||!Game1.mailbox.Contains(key))throw new Exception("Letter delivery "+key);
                        Game1.mailbox.Remove(key);Game1.mailbox.Insert(0,key);
                        location.mailbox();
                        if(Game1.activeClickableMenu is not LetterViewerMenu||!player.mailReceived.Contains(key))throw new Exception("Mailbox");
                        Game1.setMousePosition(32,32);capture="Letter"+letterIndex;rareIndex++;step=150;wait=60;break; }
                    case 16:
                        Game1.exitActiveMenu();
                        var rare=Rarity.All[rareIndex];
                        Game1.timeOfDay=rare.Start+20;
                        var map=Game1.getLocationFromName(rare.Map);
                        var spots=new List<(int X,int Y,int Distance)>();
                        for(int x=1;x<map.Map.Layers[0].LayerWidth-1;x++)
                        for(int y=1;y<map.Map.Layers[0].LayerHeight-6;y++)
                        {
                            if(!map.isTileLocationOpen(new Vector2(x,y)) || !map.isTilePassable(new Vector2(x,y))) continue;
                            for(int d=3;d<=5;d++)
                                if(map.isTileFishable(x,y+d) && map.isTileFishable(x+1,y+d) && map.isTileFishable(x-1,y+d)
                                    && map.isTileFishable(x,y+d-1) && map.isTileFishable(x,y+d+1))
                                    spots.Add((x,y,d));
                        }
                        if(spots.Count==0) throw new Exception("No south-facing cast "+rare.Map);
                        var shore=spots.OrderByDescending(v=>v.Distance).ThenBy(v=>v.Y).First();
                        cast=new Vector2(shore.X,shore.Y+shore.Distance);
                        Game1.warpFarmer(rare.Map,shore.X,shore.Y,2);
                        step=21;wait=40;break;
                    case 21:
                        var specimen=Rarity.All[rareIndex];
                        if(location.Name!=specimen.Map) throw new Exception("Warp "+location.Name);
                        if(!Context.IsPlayerFree||player.UsingTool||!player.CanMove)return;
                        player.faceDirection(2);
                        rod.beginUsing(location,0,0,player);
                        rod.isTimingCast=false;
                        rod.bobber.Set(cast*64);
                        rod.DoFunction(location,0,0,0,player);
                        if(!rod.isFishing) throw new Exception($"Unable to cast {location.Name} at {cast}, tool {player.CurrentTool}, fishing allowed {location.canFishHere()}, bobber {rod.bobber.Value}, caught {rod.fishCaught}, pulling {rod.pullingOutOfWater}, nibble {rod.isNibbling}, stamina {player.Stamina}, water {location.isTileFishable((int)cast.X,(int)cast.Y)}");
                        // Make this one scripted hook deterministic after testing normal rates above.
                        var entry=Game1.locationData[specimen.Map].Fish.Single(x=>x.Id==specimen.ItemId);
                        float chance=entry.Chance;
                        try
                        {
                            entry.Chance=1;
                            rod.isNibbling=true;
                            rod.fishingNibbleAccumulator=30;
                            rod.DoFunction(location,0,0,0,player);
                        }
                        finally { entry.Chance=chance; }
                        step=22;break;
                    case 22:
                        if(Game1.activeClickableMenu is BobberBar) {step=17;wait=26;}
                        break;
                    case 17:
                        var test=(BobberBar)Game1.activeClickableMenu;
                        if(!test.bossFish || test.difficulty!=Rarity.All[rareIndex].Difficulty || encounter.Value?.Bar!=test)
                            throw new Exception("Bar "+rareIndex+" "+test.difficulty);
                        test.bobberPosition=275;
                        test.distanceFromCatching=.62f;
                        for(int i=0;i<new[]{35,82,125}[rareIndex];i++) encounter.Value.Advance();
                        capture="Rare"+rareIndex;
                        step++;wait=5;break;
                    case 18:
                        ((BobberBar)Game1.activeClickableMenu).distanceFromCatching=1.01f;
                        step++;break;
                    case 19:
                        var target=Rarity.All[rareIndex];
                        if(!rod.fishCaught&&player.Items.CountId("(O)"+target.ItemId)==0)
                        {
                            if(e.IsMultipleOf(60))File.WriteAllText(file,$"Awaiting {target.Name} landed={target.Landed} fishing={rod.isFishing} using={player.UsingTool} menu={Game1.activeClickableMenu}");
                            return;
                        }
                        if(!target.Landed) throw new Exception("Daily lock "+rareIndex);
                        if(rod.fishCaught)rod.doneHoldingFish(player);
                        step++;wait=25;break;
                    case 20:
                        var landed=Rarity.All[rareIndex];
                        if(player.Items.CountId("(O)"+landed.ItemId)<1 || landed.Available) throw new Exception("Delivery "+landed.Name);
                        if(player.modData.ContainsKey("NsTut.ValleySkills/Notes/Fishing/tidefin.rare"+rareIndex))
                            throw new Exception("Unexpected species note");
                        if(++rareIndex<3) {step=16; break;}
                        File.WriteAllText(file,"PASS ship bin migration, cabin-only placement, furniture, cabin, overnight, hold, settlement, "+caught+" and three rare catches");
                        Game1.game1.Exit();break;
                }
            }
            catch(Exception ex) {File.WriteAllText(file,ex.ToString());Game1.game1.Exit();}
        };
        Helper.Events.GameLoop.GameLaunched+=(_,_)=>Helper.Events.Display.RenderedHud+=(_,e)=>{
            if(capture is not ("West" or "East" or "Centered"))return;
            e.SpriteBatch.End();
            e.SpriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
            var rt=(RenderTarget2D)e.SpriteBatch.GraphicsDevice.GetRenderTargets()[0].RenderTarget;
            using var output=File.Create(Path.Combine(Helper.DirectoryPath,capture+".png"));
            rt.SaveAsPng(output,rt.Width,rt.Height);
            // Export the actual player-facing meter for the three Field Note slides.
            if(rt.Width>=536)
            {
                string key=capture=="Centered"?"center":capture.ToLowerInvariant();
                SavePanel(rt,new Rectangle(16,90,504,175),"note-"+key);
            }
            capture=null;
        };
        void SavePanel(RenderTarget2D rt,Rectangle rect,string name)
        {
            var pixels=new Color[rect.Width*rect.Height];
            rt.GetData(0,rect,pixels,0,pixels.Length);
            using var panel=new Texture2D(rt.GraphicsDevice,rect.Width,rect.Height);
            panel.SetData(pixels);
            using var file=File.Create(Path.Combine(Helper.DirectoryPath,name+".png"));
            panel.SaveAsPng(file,rect.Width,rect.Height);
        }
        Helper.Events.Display.Rendered+=(_,e)=>{
            if(capture==null || (capture is not ("PierView" or "DockedDeck" or "Room" or "Native" or "Mine" or "Jelly" or "Vortex") && !capture.StartsWith("Rare")) || --wait>2) return;
            var rt=(RenderTarget2D)e.SpriteBatch.GraphicsDevice.GetRenderTargets()[0].RenderTarget;
            using var output=File.Create(Path.Combine(Helper.DirectoryPath,capture+".png"));
            rt.SaveAsPng(output,rt.Width,rt.Height);
            if(capture is "Native" or "Mine" or "Jelly" or "Vortex" && Game1.activeClickableMenu is BobberBar bar)
            {
                int w=capture=="Native"?520:406,h=capture=="Native"?322:290;
                int x=bar.xPositionOnScreen+82-w/2;
                int y=bar.yPositionOnScreen+12+(int)bar.bobberBarPos+bar.bobberBarHeight/2-h/2;
                if(rt.Width>=w&&rt.Height>=h)SavePanel(rt,new Rectangle(Math.Clamp(x,0,rt.Width-w),Math.Clamp(y,0,rt.Height-h),w,h),
                    "lesson-"+(capture=="Native"?"reel":capture.ToLowerInvariant()));
            }
            capture=null;
        };
        Helper.Events.Display.RenderedActiveMenu+=(_,e)=>{
            if(capture==null || capture is "West" or "East" or "Centered" or "PierView" or "DockedDeck" or "Room" or "Native" or "Mine" or "Jelly" or "Vortex" || capture.StartsWith("Rare") || --wait>2) return;
            try
            {
                e.SpriteBatch.End();
                e.SpriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
                var d=e.SpriteBatch.GraphicsDevice;
                var rt=(RenderTarget2D)d.GetRenderTargets()[0].RenderTarget;
                using var output=File.Create(Path.Combine(Helper.DirectoryPath,capture+".png"));
                if(capture is "LaunchDate" or "CabinOrder"&&Game1.activeClickableMenu is BuildMenu order)
                    SavePanel(rt,order.Whole,"Shipyard-"+capture);
                if(capture=="Build"&&Game1.activeClickableMenu is BuildMenu build)
                {
                    SavePanel(rt,build.Whole,"lesson-donate");
                    SavePanel(rt,build.Materials,"lesson-materials");
                }
                if(capture=="Chart"&&trip!=null)
                {
                    SavePanel(rt,trip.SchoolPanel(),"note-school");
                    SavePanel(rt,trip.SailPanel(),"lesson-sail");
                }
                if(capture=="Surface"&&trip!=null)SavePanel(rt,trip.DepthPanel(),"lesson-depth");
                if(trip!=null)
                    foreach(var (rect,name) in trip.SonarPanels(capture))SavePanel(rt,rect,"lesson-"+name);
                // Capture only the lesson panel from the 1920x1080 test viewport.
                if(capture=="Careers")
                {
                    var region=new Rectangle(705,444,614,198);
                    var pixels=new Color[region.Width*region.Height];
                    rt.GetData(0,region,pixels,0,pixels.Length);
                    using var panel=new Texture2D(d,region.Width,region.Height);
                    panel.SetData(pixels);
                    panel.SaveAsPng(output,panel.Width,panel.Height);
                }
                else rt.SaveAsPng(output,rt.Width,rt.Height);
                capture=null;
            }
            catch(Exception ex) { File.WriteAllText(file,ex.ToString()); Game1.game1.Exit(); }
        };
    }
}

internal sealed partial class Voyage
{
    internal void ToggleMotion()
    {
        Go(View.Deck);
        commands.Single(c=>c.Label.StartsWith("Boat motion")).Run();
    }
    private void ClickMap(int command)
    {
        var pt=commands[command].Rect.Center;
        var pos=R(pt.X,pt.Y,1,1);
        receiveLeftClick(pos.X,pos.Y);
    }
    internal void TestSelectDepth(float value)=>SelectDepth(value);
    internal float TestDepth=>depth;
    internal int TestArea=>index;
    internal string? TestPendingSailToken=>pendingSail?.Item;
    internal void RequestChartTrip(int area,int row)
    {
        if(view!=View.Chart)throw new Exception("Chart did not open");
        int start=index,n=chart!.Regions.Length;
        ClickMap(Array.FindIndex(chart.Regions,p=>p.Area==area));
        ClickMap(n+row);
        if(index!=start||destinationSite!=area||aim!=row)throw new Exception("Route preview");
        ClickMap(n+5);
    }
    internal void ChartTrip(int area,int row)
    {
        bool departing=Departing;
        RequestChartTrip(area,row);
        if(ModEntry.Trip.Area!=area||!departing&&index!=area)throw new Exception("Sailing");
    }
    internal void PromptReturn(){OpenDeck();Ashore();}
    internal void Launch(){OpenChart();ChartTrip(2,0);}
    internal void Return()=>Ashore();
    internal string TestExitNotice=>notice;
    internal void Check(FishingRod rod)
    {
        void Check(bool ok,string msg) { if(!ok) throw new Exception(msg); }
        for(int i=0;i<18;i++)
        {
            var item=ItemRegistry.Create("(O)"+Sea.Id(i));
            Check(item.DisplayName==Sea.Species[i].Name && item.canBeShipped(),"item "+i+" "+item.DisplayName);
        }
        for(int i=0;i<100;i++)
        {
            var chart=Sea.Chart(123,i);
            Check(chart.SequenceEqual(Sea.Chart(123,i)) && chart.Count(s=>s.Wreck)==1,"chart");
        }
        Check(sites.Length==5,"regions");
        foreach(bool prop in new[]{false,true})
        {
            int[] expected=prop?new[]{50,70,90,110,130}:new[]{60,100,140,180,220};
            for(int a=0;a<5;a++)
            {
                Check(Sea.PassageCost(-1,a,prop,0)==expected[a]&&Sea.PassageCost(-1,a,prop,9)==expected[a],"launch");
                Check(Sea.PassageCost(a,-1,prop,0)==0&&Sea.PassageCost(a,a,prop,3)==0,"free return or stay");
                for(int b=0;b<5;b++)
                {
                    if(a==b)continue;
                    int Hop(int nights)=>Sea.PassageCost(a,b,prop,nights);
                    Check(Hop(0)>Hop(1)&&Hop(1)>Hop(2)&&Hop(2)>Hop(3)&&Hop(3)==Hop(90)&&Hop(3)>0,"overnight price");
                    Check(expected[a]+Hop(0)>=expected[b],"split departure bypass");
                }
            }
        }
        foreach(var pool in FishingPools.Areas)
            foreach(var visitor in pool)
                Check(!ItemRegistry.GetDataOrErrorItem("(O)"+visitor.ItemId).IsErrorItem,"pool fish");
        Check(!FishingPools.Areas[0][2].Matches("spring",1200,false)&&FishingPools.Areas[0][2].Matches("spring",1900,false),"time gate");
        Check(!FishingPools.Areas[2][1].Matches("spring",1200,true)&&!FishingPools.Areas[3][3].Matches("summer",1200,true),"weather and season");
        Player.experiencePoints[1]=20000;
        // Earlier XP-threshold checks deliberately visited every rank. Reset
        // this isolated *farm* fixture as well; lowering personal XP must not
        // pretend durable farm navigation/gear unlocks have been revoked.
        ModEntry.SetFarmRankFixture(11);
        Check(MaxDepth==15 && Rank==11&&ModEntry.FarmRank==11,"first trip");
        Check(view==View.Chart&&Departing,"boarding chart");
        receiveScrollWheelAction(-1);
        Check(firstFish==1,"mouse scroll");
        var grip=R(Thumb.Center.X,Thumb.Center.Y,1,1);
        receiveLeftClick(grip.X,grip.Y);
        leftClickHeld(grip.X,grip.Y+700);
        releaseLeftClick(grip.X,grip.Y+700);
        Check(firstFish==MaxFirst&&commands[chart!.Regions.Length+4].Label==ChartPool.Last().Name,"scroll handle");
        ClickMap(chart!.Regions.Length);
        Check(aim==5,"scroll selection");
        ClickMap(1);
        Check(firstFish==0,"new region resets list");
        Check(!commands[chart!.Regions.Length+5].Enabled,"locked route");
        receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.DPadLeft);
        receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
        Check(aim==0&&index==-1,"controller fish preview");
        receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.A);
        Check(selected==chart.Regions.Length+5&&index==-1,"controller confirmation");
        receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Up);
        Check(destinationSite==0,"keyboard selection");
        Sail(3); Buy(1);
        Check(index==-1 && !Has(1),"rank gates");
        Player.experiencePoints[1]=87500;
        ModEntry.RefreshFarmRankFixture();
        Check(ModEntry.FarmRank==20,"shared rank promoted from real farmer XP");
        int budget=Sea.Parts.Sum(p=>p.Cost);
        Check(budget==500_000,"full ship fitting cost");
        Player.Money=budget;
        CheckDailySchools();
        int baseFare=Energy(4);
        var rough=new Site(0,2,0,false,0);
        int baseCurrent=CurrentAt(rough);
        Check(baseFare==220&&baseCurrent>=2,"standard equipment");
        for(int i=0;i<Sea.Parts.Length;i++)
        {
            int cash=Player.Money;
            var part=Sea.Parts[i];
            void Submit()=>ModEntry.Send("buy",i,count:ModEntry.Trip.Leg);
            Submit();
            Check(ModEntry.Refit==null&&Player.Money==cash,"missing materials accepted");
            var names=new Dictionary<string,string>{{"336","Gold Bar"},{"709","Hardwood"},{"335","Iron Bar"},
                {"337","Iridium Bar"},{"338","Refined Quartz"},{"787","Battery Pack"},{"848","Cinder Shard"},
                {"852","Dragon Tooth"},{"74","Prismatic Shard"},{"428","Cloth"},{"910","Radioactive Bar"},{"896","Galaxy Soul"}};
            foreach(var m in part.Materials)
            {
                Check(Game1.objectData[m.Id].Name==names[m.Id],"Wrong fitting material "+m.Id);
                Player.addItemToInventoryBool(ItemRegistry.Create(m.Key,m.Count));
            }
            Player.Money=part.Cost-1;
            Go(View.Yard);selected=i;Accept();
            Check(!commands[7].Enabled,"underfunded installation");
            Submit();
            Check(ModEntry.Refit==null&&Player.Money==part.Cost-1&&part.Materials.All(m=>Player.Items.CountId(m.Key)==m.Count),"host rejected underfunded purchase");
            Player.Money=cash;
            ModEntry.CheckInvalidOrders(i);
            Go(View.Yard);
            selected=i;
            Accept();
            Check(Player.Money==cash&&selected==7&&commands[7].Enabled,"preview before spending "+i);
            Accept();
            Submit();
            int due=Game1.Date.TotalDays+part.Nights;
            Check(!Has(i)&&ModEntry.Refit==(i,due)&&cash-Player.Money==part.Cost&&
                part.Materials.All(m=>Player.Items.CountId(m.Key)==0),"deferred single charge: "+part.Name);
            float before=Player.Stamina;
            Go(View.Chart);
            Check(!commands[chart!.Regions.Length+5].Enabled,"chart allowed crossing during refit");
            var order=ModEntry.CreateSailOrder(0,Guid.NewGuid().ToString("N"));
            ModEntry.Dispatch(order);
            Check(ModEntry.ReadSailReply(Player.UniqueMultiplayerID) is {Accepted:false} denial&&denial.Token==order.Item&&
                denial.Reason==ModEntry.YardHold&&ModEntry.Trip.Area<0&&before==Player.Stamina,"host allowed crossing during refit");
            ModEntry.AdvanceRefit(due-1);
            Check(!Has(i)&&ModEntry.Refit!=null,"early work");
            ModEntry.AdvanceRefit(due);
            ModEntry.AdvanceRefit(due);
            Submit();
            Check(Has(i)&&ModEntry.Refit==null&&cash-Player.Money==part.Cost,"completion: "+part.Name);
        }
        Check(Player.Money==0,"all fittings installed for the exact budget");
        Go(View.Deck);
        Check(Energy(4)==130&&CurrentAt(rough)==baseCurrent-1,"propeller and plates");
        float startingEnergy=Player.Stamina;
        int fare=Energy(4);
        var originalLocation=Player.currentLocation;
        try
        {
        // These tightly synchronous calculator assertions use an explicitly
        // already-aboard farmer fixture. The real two-player physical lobby
        // and async boarding are exercised by the native crew acceptance.
        Player.currentLocation=Game1.getLocationFromName(ModEntry.Boat);
        Player.Stamina=fare;
        Sail(4);
        Check(ModEntry.Trip.Area==-1&&Player.Stamina==fare,"insufficient energy spent by chart");
        ModEntry.Dispatch(ModEntry.CreateSailOrder(4,Guid.NewGuid().ToString("N")));
        Check(ModEntry.Trip.Area==-1&&Player.Stamina==fare,"host accepted exhausted navigator");
        Player.Stamina=startingEnergy;
        var preNetItems=Player.Items.ToArray();
        for(int slot=0;slot<Player.Items.Count;slot++)Player.Items[slot]=ItemRegistry.Create("(O)388",999);
        Sail(4);
        Check(Player.Items.All(i=>i?.ItemId=="388"&&i.Stack==999),"full backpack unchanged by net");
        for(int slot=0;slot<preNetItems.Length;slot++)Player.Items[slot]=preNetItems[slot];
        Check(Player.Stamina==startingEnergy-fare&&ModEntry.Trip.Area==4,"departure fare and accepted crossing");
        // The actual port-to-deck handoff is asynchronous and exercised by the
        // native crew test. This synchronous chart/gear/catch calculator test
        // deliberately advances its local voyage model to the accepted state.
        SyncSite(ModEntry.Trip.Area);
        var net=TrawlHaul.Select(sites[4],300,Game1.currentSeason,Game1.timeOfDay,Game1.isRaining,false)
            ??throw new Exception("Missing Abyss trawl candidate");
        Check(ModEntry.RefitBlocker(Player,0)=="Return to port to install upgrades.","offshore refit lock");
        var netLot=ModEntry.Trip.Cargo.Single();
        Check(index==4&&MaxDepth==300&&ModEntry.Trip.TrawlDay==Game1.Date.TotalDays
            &&(net.ItemId==Sea.Id(9)||net.ItemId==Sea.Id(10))&&netLot.Owner==Player.UniqueMultiplayerID
            &&netLot.Id=="(O)"+net.ItemId&&netLot.Quality==0&&netLot.Count==net.Count
            &&netLot.Price==ModEntry.PortPrice((StardewValley.Object)net.Stack(),Player.UniqueMultiplayerID),"Abyss trawl cargo");
        ModEntry.PayPassage();
        Check(ModEntry.Trip.Cargo.Single()==netLot&&ModEntry.Trip.LastPacked.Count==0,"duplicate trawl or fake manual deposit");
        // Leave the autonomous haul for the native multiplayer settlement
        // test; the remaining solo fixture tests manual shipping in isolation.
        ModEntry.ClearTrawlFixture();
        var coast=sites[0] with {School=3};
        Check(TrawlHaul.Select(coast,15,"spring",900,false,false)==new TrawlHaul("129",2,true)
            &&TrawlHaul.Select(coast,15,"spring",900,false,true)==new TrawlHaul("129",4,true),"seasonal trawl pair + Captain");
        Check(TrawlHaul.Select(coast,15,"winter",900,false,true) is {Count:2,School:false,ItemId:not "129"}
            &&TrawlHaul.Select(coast,8,"spring",900,false,false) is {Count:1,School:false,ItemId:not "129"},"inactive or deep school");
        Check(TrawlHaul.Select(sites[4],40,"spring",900,false,false)==null
            &&TrawlHaul.Select(sites[4] with {School=0},300,"spring",1200,false,false)==new TrawlHaul(Sea.Id(10),1,false),
            "no out-of-reach, timed, submarine or special trawl catches");
        CheckSchoolOdds();
        CheckSonar(rod);
        // Passive observation from the pier does not reveal an anchored
        // region; the accepted navigator crossing does.
        Player.currentLocation=Game1.getLocationFromName("Beach");
        if(!ModEntry.Aboard(Player.currentLocation.Name))
        {
            const string note="NsTut.ValleySkills/Notes/Fishing/tidefin.area4";
            Player.modData.Remove(note);
            ObserveRegion();
            Check(!Player.modData.ContainsKey(note),"shore chart does not discover region");
            ObserveRegion(true);
            Check(Player.modData.ContainsKey(note),"navigator crossing discovers region");
        }
        // Subsequent synthetic crossings exercise the real host admission from
        // an already-aboard farmer fixture, not an illegal offshore shore join.
        Player.currentLocation=Game1.getLocationFromName(ModEntry.Boat);
        SelectDepth(285);
        Check(new Voyage(api,helper).depth==285,"same-region depth on reconnect");
        Check(Bite(new FishingRod(1)).ItemId=="152","training rod respects the Abyss pool");
        Sail(Array.FindIndex(sites,s=>s.Wreck));
        Rescue(); Rescue();
        Check(Count(17)==1,"salvage");
        last=0;releaseXp=10;
        Sail(0);
        Check(last==-1&&releaseXp==0&&!commands.Any(c=>c.Label=="Release one"),"departure clears release entitlement");
        var coastal=Pool.Where(x=>x.Active).Select(x=>x.ItemId).ToHashSet();
        depth=12;
        bool anchovy=false;
        var tally=new Dictionary<string,int>();
        for(int n=0;n<1000;n++)
        {
            var id=Bite(rod).ItemId;
            Check(coastal.Contains(id),"active pool only");
            tally[id]=tally.GetValueOrDefault(id)+1;
            anchovy|=id=="129";
        }
        Check(anchovy,"spring visitor at 12 m");
        Check(tally.Count>=5&&tally.Values.Max()<600,"mixed coastal catch");
        File.WriteAllText(Path.Combine(helper.DirectoryPath,"mix.txt"),"12 m mix "+string.Join(", ",tally.Select(p=>p.Key+"="+p.Value)));
        foreach(int area in Enumerable.Range(0,5))
        {
            int prior=index;
            index=area;
            foreach(var entry in Pool.Where(p=>p.Active))
            {
                depth=entry.Depth;
                var odds=Mix(rod).ToArray();
                Check(odds.Length>=4&&odds.Max(p=>p.Weight)/odds.Sum(p=>p.Weight)<.65,"regional variety");
                Check(Fish(odds.MaxBy(p=>p.Weight).Lane)==entry.Id,"depth preference");
            }
            index=prior;
        }
        // The regional net no longer guarantees a minnow. Supply the two
        // distinct grades explicitly for this independent livewell check.
        if(Count(0)>0)Consume(0,Count(0));
        Give(0);
        Player.addItemToInventoryBool(ItemRegistry.Create("(O)"+Sea.Id(0),1,2));
        Tank();
        Check(Read("pair")!="","stock");
        Check(AfterNight(3,"Naturalist")==0&&AfterNight(0,"Naturalist")==0&&AfterNight(3,"Hunter")==2,"specialization while stocked");
        var predator=Predator()!;
        double Weight()=>Mix(rod).Single(p=>Fish(p.Lane)==predator.Id).Weight;
        double attracted=Weight();
        Write("chum","off");
        Check(Math.Abs(attracted-2*Weight())<.0001,"predator attraction");
        // No empty slots: two partial matching stacks still accept two parents.
        var savedItems=Player.Items.ToArray();
        string savedQuality=Read("broodQuality"),savedNights=Read("nights"),savedChum=Read("chum");
        int savedPair=Pair;
        for(int slot=0;slot<Player.Items.Count;slot++)Player.Items[slot]=ItemRegistry.Create("(O)388",999);
        Write("broodQuality","2,2");
        for(int slot=0;slot<2;slot++)
        {
            var partial=ItemRegistry.Create("(O)"+Sea.Id(savedPair),1,2);
            partial.Stack=partial.maximumStackSize()-1;
            Player.Items[slot]=partial;
        }
        ReturnPair();
        Check(Pair<0&&Player.Items[0].Stack==Player.Items[0].maximumStackSize()&&
            Player.Items[1].Stack==Player.Items[1].maximumStackSize(),"livewell return across partial stacks");
        for(int slot=0;slot<savedItems.Length;slot++)Player.Items[slot]=savedItems[slot];
        Write("pair",savedPair);Write("broodQuality",savedQuality);Write("nights",savedNights);Write("chum",savedChum);
        ReturnPair();
        Check(Pair<0&&Player.Items.Any(it=>it?.ItemId==Sea.Id(0)&&it.Quality==2),"pair quality");
        Tank();
        Write("nights",0);
        ReturnPair();
        Check(Pair>=0,"protect uncollected offspring");
        int before=Count(0);
        Tank();Tank();
        Check(Count(0)==before+1,"breed");
        // Start the independent four-leg hunt fixture with a rested navigator.
        Player.Stamina=Player.MaxStamina;
        for(int i=0;i<3;i++)
        {
            Sail(track+1);
            commands.Single(c=>c.Label=="Track wake").Run();
        }
        Sail(4);
        Check(Giant,"trail");
        Check(new Voyage(api,helper).track==3,"wake progress on reconnect");
        int oldXp=Player.experiencePoints[1];
        Player.experiencePoints[1]=20000;
        var guest=new Voyage(api,helper);
        Check(guest.depth<=guest.MaxDepth&&!guest.commands.Any(c=>c.Label=="Salvage"),"novice guest at depth");
        Player.experiencePoints[1]=oldXp;
        depth=285;
        Check(Bite(rod).ItemId!=Sea.Id(Boss),"no bait");
        Give(Bait);
        drifting=rod;
        for(int i=0;i<120;i++)schoolTrack.Step(3,1,0,.05f);
        Check(schoolTrack.Accuracy==0&&Bite(rod).ItemId==Sea.Id(Boss) && Count(Bait)==0,"bait in full drift");
        ResetDrift();
        var boss=new BobberBar(Sea.Id(Boss),.8f,false,new(),null,true);
        foreach(float progress in new[]{.3f,.6f,.9f}) {boss.distanceFromCatching=progress;Tune(boss);}
        Check(phase==3 && boss.motionType==1,"three stages");
        Record("(O)"+Sea.Id(Boss));
        Check(!Giant,"daily");
        Sail(0);
        foreach (var path in new[]{"biology","angler"})
        {
            Player.modData["NsTut.ValleySkills/Fishing/15"]=path;
            Check(Career==path,"career");
            foreach(var choice in path=="biology"?new[]{"Naturalist","Oceanographer"}:new[]{"Hunter","Captain"})
            {
                Write("specialty","");
                Go(View.Career);
                commands.Single(c=>c.Label==choice).Run();
                Check(Spec==choice,"specialization");
            }
        }
        Write("specialty","");
        clock=0;
        depth=8;
        }
        finally{Player.currentLocation=originalLocation;}
    }
    private Site? savedSite;
    private float savedDepth;
    internal void ShowDrift(FishingRod rod,int sign)
    {
        if(savedSite==null){savedSite=Here;savedDepth=depth;}
        depth=66;
        sites[index]=Here with {Current=2+(Has(1)?1:0),Phase=sign<0?1:0};
        if(sign!=0)
        {
            if(drifting!=null)rod.bobber.Set(splash);
            drifting=null;
            for(int i=0;i<80;i++)MoveFloat(rod,2,sign,0,.05f);
            if(sign*schoolTrack.Pull<70)throw new Exception("Directional drift");
        }
        else
        {
            for(int i=0;i<120;i++)MoveFloat(rod,2,1,schoolTrack.Error>4?-1:0,.05f);
            if(Math.Abs(schoolTrack.Error)>SchoolTrack.Radius||schoolTrack.Accuracy<.98)throw new Exception("Recenter");
        }
    }
    internal void EndDriftCheck(FishingRod rod)
    {
        sites[index]=savedSite!;
        depth=savedDepth;
        rod.bobber.Set(splash);
        ResetDrift();
    }
    internal void VerifyDrift(FishingRod rod)
    {
        var start=rod.bobber.Value;
        for(int i=0;i<120;i++)MoveFloat(rod,3,1,0,.05f);
        if(rod.bobber.X!=start.X+108||WorkingDepth>=depth||schoolTrack.Accuracy!=0)
            throw new Exception("Storm drift");
        float offshoreDepth=WorkingDepth;
        // Tidefin row 18: one pixel of clearance before the west edge of the deck.
        // The sprite cannot cross the hull, but blocked motion must not erase tension.
        ResetDrift();
        rod.bobber.Set(new Vector2(18*64-11,18*64+32));
        for(int i=0;i<120;i++)MoveFloat(rod,3,1,0,.05f);
        if(rod.bobber.X>=18*64-10||schoolTrack.Accuracy!=0||WorkingDepth!=offshoreDepth)
            throw new Exception("Hull incorrectly shelters line");
        for(int i=0;i<35;i++)MoveFloat(rod,3,1,-1,.05f);
        if(Math.Abs(schoolTrack.Error)>SchoolTrack.Radius||schoolTrack.Accuracy>.2)
            throw new Exception("Last-second steering erased drift");
        for(int i=0;i<60;i++)MoveFloat(rod,3,1,-1,.05f);
        if(schoolTrack.Pull>-100)throw new Exception("Holding should overshoot");
        ResetDrift();
        rod.bobber.Set(start);
        MoveFloat(rod,0,-1,1,.05f);
        if(rod.bobber.Value!=start||WorkingDepth!=depth||schoolTrack.Accuracy!=1)
            throw new Exception("Calm or recast");
        ResetDrift();
    }
    internal string CheckDrag(bool surface)
    {
        Go(View.Cast);
        var pos=R(LineX,DepthY(depth),1,1).Location;
        receiveLeftClick(pos.X,pos.Y);
        var end=R(LineX,surface?50:525,1,1).Location;
        leftClickHeld(end.X,end.Y);
        releaseLeftClick(end.X,end.Y);
        leftClickHeld(pos.X,pos.Y);
        if(depth!=(surface?0:MaxDepth))throw new Exception("Depth drag or release");
        return surface?"Surface":"Seabed";
    }
    internal void PreviewFitting()
    {
        foreach(var s in Sea.Parts[1].Materials)Player.addItemToInventoryBool(ItemRegistry.Create(s.Key,s.Count));
        Go(View.Yard);
        receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
        if(selected!=1)throw new Exception("Shipyard directional navigation");
        Game1.setMousePosition(12,12);
        Accept();
    }
    // Disposable capture farm only. Use the live menu actions and drawing code.
    internal string? LessonSetup(int scene)
    {
        void Visit(int area)
        {
            Player.Stamina=Player.MaxStamina;
            Go(View.Deck);
            if(area!=index)Sail(area);
        }
        if(scene>=1&&scene<=5)
        {
            OpenChart();PickRegion(scene-1);
            return "Area"+scene;
        }
        switch(scene)
        {
            case 0: Write("giant","");track=0;Go(View.Deck);return "Home";
            case 6: Visit(1);return "Wake";
            case 7: commands.Single(c=>c.Label=="Track wake").Run();OpenChart();return "Trail";
            case 8: Visit(2);commands.Single(c=>c.Label=="Track wake").Run();Visit(3);
                commands.Single(c=>c.Label=="Track wake").Run();OpenChart();PickRegion(4);return "Clue";
            case 9: Write("salvage","");Visit(4);return "Wreck";
            case 10: Rescue();Go(View.Log);page=1;return "Medal";
            case 11: depth=285;trackedLane=3;Go(View.Cast);return "Giant";
            case 12: Visit(0);Go(View.Tank);return "Minnow";
            case 13: ReturnPair();Give(1);Give(1);commands[1].Run();Tank();return "Mullet";
            case 14: Visit(1);ReturnPair();pairIndex=0;Tank();return "Reef";
            case 15: Player.modData["NsTut.ValleySkills/Fishing/15"]="biology";Go(View.Career);return "Biology";
            case 16: Visit(2);trackedLane=6;depth=142;Go(View.Cast);return "Shelf";
            case 17: Visit(3);depth=88;Go(View.Cast);return "Night";
            case 18: Visit(4);depth=267;Go(View.Cast);return "Deep";
            case 19: Visit(0);Go(View.Deck);commands.Single(c=>c.Label.StartsWith("Boat motion")).Run();return "Still";
            case 20: depth=33;Go(View.Cast);return "Coast";
            case 21: Visit(1);depth=35;Go(View.Cast);return "Ray";
            case 22: Visit(2);depth=71;Go(View.Cast);return "Tuna";
            case 23: Go(View.Deck);Give(8);pending=8;Record("(O)"+Sea.Id(8));Go(View.Deck);return "Caught";
            case 24: Go(View.Release);return "Choice";
            case 25: Go(View.Log);page=0;return "Logged";
            case 26: OpenChart();PickRegion(1);aim=2;return "Aim";
            case 27: Go(View.Deck);return "Controls";
            case 28: Release();return "Released";
            case 29: OpenChart();PickRegion(4);ScrollList(5);return "Scroll";
            case 30: Go(View.Yard);selected=0;return "Parts";
            case 31: Visit(0);Go(View.Tank);return "More";
            case 32: Go(View.Deck);Ashore();return "Return";
            default:return null;
        }
    }
    internal void CheckLures()
    {
        Go(View.Tank);
        int parent=Pair;
        if(parent!=0||Predator()?.Id!=708||TargetFor(1,0)?.Id!=267)throw new Exception("Coastal preferences");
        commands.Single(c=>c.Label=="Lure guide").Run();
        for(int area=0;area<5;area++)
        for(int fish=0;fish<15;fish++)
        {
            commands[fish].Run();
            var target=TargetFor(guideFish,area);
            if(target==null||target.Id==fish||target.Depth>Sea.Limit(Rank,Has(5))||!target.Active||guideFish!=fish)
                throw new Exception($"Guide target {area}/{fish}");
        }
        Back();
        if(view!=View.Tank||Pair!=parent)throw new Exception("Guide changed pair");
        OpenGuide();
    }
    internal void CheckTank(int stage)
    {
        if(stage==0){Write("nights",0);Go(View.Tank);}
        if(stage==1){Write("nights",Cycle);ReturnPair();}
        if(stage==2){Tank();if(Pair!=0)throw new Exception("Restock");}
    }
    internal string? Screen(int i)
    {
        if(i>9) return null;
        var mode=(View)(i-1);

        // The route change cleared the last catch. Enter release through
        // its real deck action with an owned fish, never a -1 species index.
        if(mode==View.Release)
        {
            if(Count(0)==0)Give(0);
            pending=0;
            Record("(O)"+Sea.Id(0));
            Go(View.Deck);
            commands.Single(c=>c.Label=="Release one").Run();
        }
        else Go(mode);
        Game1.setMousePosition(10,10);
        if(mode==View.Chart)
        {
            ClickMap(3);
            sites[3]=sites[3] with {School=1};
            ClickMap(chart!.Regions.Length+1);
        }
        return mode.ToString();
    }
}
