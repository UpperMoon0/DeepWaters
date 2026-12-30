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
            int i=Context.ScreenId;
            if(i==0&&++tick>2900){Log("FAIL Timeout");Game1.game1.Exit();return;}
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
                Game1.player.modData[BuiltKey]="1";Game1.player.useSeparateWallets=true;started=true;
                GameRunner.instance.AddGameInstance(PlayerIndex.Two);return;
            }
            var p=Game1.player;
            if(i==1&&Game1.activeClickableMenu is CharacterCustomization){p.Name="Mate";p.isCustomized.Value=true;Game1.exitActiveMenu();}
            if(stage[i]==0&&Context.IsPlayerFree)
            {
                p.fishingLevel.Value=10;p.experiencePoints[1]=40000;p.Items[0]=new FishingRod(3);
                p.Items[1]=ItemRegistry.Create("(O)"+Sea.Id(0),i+1,2);
                Game1.warpFarmer("Beach",43,35,1);stage[i]++;return;
            }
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
            {Log("joined "+Trip.Crew.Count);Game1.exitActiveMenu();Game1.warpFarmer(Cabin,10,7,2);stage[i]++;return;}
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
            if(i==0&&stage.All(x=>x==9)&&e.IsMultipleOf(120)){Send("return");stage[0]=10;stage[1]=10;}
            if(stage[i]==10&&Game1.activeClickableMenu is Ledger)
            {Log("report "+p.Money);if(p.Money!=cash[i]+(i==0?187:374))throw new Exception("Payout mismatch");Game1.activeClickableMenu.exitThisMenu();stage[i]=8;}
            if(i==0&&stage.All(s=>s==8)){Log("PASS");Game1.game1.Exit();}
        }catch(Exception ex){Log(ex.ToString());Game1.game1.Exit();}
        };
    }
}
