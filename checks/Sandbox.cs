using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

// Compiled only for the disposable test farm. Never include in distribution builds.
public sealed partial class ModEntry
{
    partial void RegisterChecks()
    {
        string file=Path.Combine(Helper.DirectoryPath,"result.txt");
        if (!File.Exists(Path.Combine(Helper.DirectoryPath,"run-in-sandbox"))) return;
        bool boot=false;
        int step=0,wait=0;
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
                if (!boot || !Context.IsWorldReady || e.Ticks<260 || Game1.fadeToBlack || Game1.locationRequest!=null || capture!=null) return;
                Game1.saveOnNewDay=false;
                if (step==0) { Game1.warpFarmer("Beach",27,33,2); wait=55; step++; return; }
                if (wait-->0) return;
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
                    trip=new Voyage(api,Helper);
                    Game1.activeClickableMenu=trip;
                    trip.Check();
                }
                if(Game1.activeClickableMenu!=trip) throw new Exception($"Closed at {step} in {Game1.currentLocation.Name} {Game1.activeClickableMenu}"); capture=trip!.Screen(step++);
                if(capture==null) { File.WriteAllText(file,"PASS"); Game1.game1.Exit(); }
                wait=5;
            }
            catch(Exception ex) {File.WriteAllText(file,ex.ToString());Game1.game1.Exit();}
        };
        Helper.Events.Display.RenderedActiveMenu+=(_,e)=>{
            if(capture==null || --wait>2) return;
            try
            {
                e.SpriteBatch.End();
                e.SpriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
                var d=e.SpriteBatch.GraphicsDevice;
                var rt=(RenderTarget2D)d.GetRenderTargets()[0].RenderTarget;
                using var output=File.Create(Path.Combine(Helper.DirectoryPath,capture+".png"));
                rt.SaveAsPng(output,rt.Width,rt.Height);
                capture=null;
            }
            catch(Exception ex) { File.WriteAllText(file,ex.ToString()); Game1.game1.Exit(); }
        };
    }
}

internal sealed partial class Voyage
{
    internal void Check()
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
        for(int i=0;i<=9;i++)
        {
            var battle=new Fight();
            int result=0;
            for(int t=0;t<3500 && result==0;t++)
                result=battle.Step(1f/60,!battle.Surge && battle.Tension<78,i,false,i>4);
            Check(result==1,"unwinnable "+i);
        }
        Player.experiencePoints[1]=20000;
        Check(MaxDepth==15 && Rank==11,"first trip");
        Sail(3); Buy(1);
        Check(index==0 && !Has(1),"rank gates");
        Player.experiencePoints[1]=87500;
        Player.Money=50000;
        for(int i=0;i<7;i++)
        {
            int cash=Player.Money;
            Buy(i); Buy(i);
            Check(cash-Player.Money==Sea.Parts[i].Cost,"purchase");
        }
        Sail(14);
        Check(index==14 && MaxDepth==300 && Count(0)==1,"travel");
        Sail(Array.FindIndex(sites,s=>s.Wreck));
        Rescue(); Rescue();
        Check(Count(17)==1,"salvage");
        Sail(0);
        Cast();
        depth=LaneDepth(0);
        clock=-Here.Phase/.75f;
        for(int i=0;i<500 && Target()<0;i++) clock+=.03f;
        Check(Target()>=0,"no fish");
        Hook();
        Check(view==View.Reel,"hook");
        int old=Count(hooked),xp=Player.experiencePoints[1];
        fight.Progress=101;
        update(new GameTime(TimeSpan.Zero,TimeSpan.FromSeconds(.01)));
        Check(view==View.Landed,"land");
        Land(false); Land(false);
        Check(Count(hooked)==old+1 && Player.experiencePoints[1]>xp,"catch and XP");
        Tank();
        Check(Read("pair")!="","stock");
        Write("spawn",day);
        int before=Count(0);
        Tank();Tank();
        Check(Count(0)==before+1,"breed");
        var backup=Player.Items.ToArray();
        for(int i=0;i<Player.MaxItems;i++) Player.Items[i]=ItemRegistry.Create("(O)388",999);
        Go(View.Landed);
        xp=Player.experiencePoints[1];
        Land(false);
        Check(view==View.Landed && Player.experiencePoints[1]==xp,"full backpack");
        for(int i=0;i<backup.Length;i++) Player.Items[i]=backup[i];
        Land(true);
        Check(Player.experiencePoints[1]>xp,"release");
        for(int i=0;i<3;i++)
        {
            Sail((track+1)*3+Trail);
            commands.Single(c=>c.Label=="Track wake").Run();
        }
        Sail(12+Trail);
        Check(Giant,"trail");
        depth=285;
        for(int i=0;i<500 && Target()!=3;i++) clock+=.03f;
        Check(Target()==3,"boss target");
        Hook();
        Check(view!=View.Reel,"bait gate");
        Give(Bait);
        Hook();
        Check(view==View.Reel && Count(Bait)==0,"paid bait");
        for(int i=1;i<=3;i++)
        {
            Check(stage==i,"stage");
            fight.Progress=101;
            update(new GameTime(TimeSpan.Zero,TimeSpan.FromSeconds(.01)));
        }
        Check(view==View.Landed,"giant landing");
        Land(false);
        Check(Count(Boss)==1 && !Giant,"daily giant");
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
        fight=new Fight();
    }
    internal string? Screen(int i)
    {
        if(i>9) return null;
        var mode=(View)(i-1);
        if(mode==View.Reel) index=12;
        Go(mode);
        return mode.ToString();
    }
}
