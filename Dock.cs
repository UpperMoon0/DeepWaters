using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private const string BuiltKey=Sea.Key+"built";
    private static readonly Rectangle Berth=new(46,30,14,9);
    private static readonly Rectangle Gangway=new(44,35,4,1);
    private static readonly Rectangle Wheelhouse=new(18,16,4,2);
    private static readonly Point BoardingTile=new(45,35), DeckGangway=new(18,18), PierExit=new(43,35);
    private static readonly StardewModdingAPI.Utilities.PerScreen<long> nextBoardAttempt=new(()=>0L);
    private static bool Docked=>Trip.Area<0;
    private static bool WalkingEast(Farmer f)=>f.FacingDirection==1&&(f.isMoving()||f.movementDirections.Contains(1));
    private static bool WalkingWest(Farmer f)=>f.FacingDirection==3&&(f.isMoving()||f.movementDirections.Contains(3));
    private static bool AtDeckGangway(Farmer f)=>f.currentLocation?.Name==Boat&&f.TilePoint==DeckGangway;
    private Texture2D? hull,mooring,construction;
    private Texture2D Flag => flag??=Helper.ModContent.Load<Texture2D>("assets/pennant.png");
    private Texture2D? flag;
    private static bool Built => Game1.MasterPlayer.modData.ContainsKey(BuiltKey);

    private Texture2D? hudMarks;
    private void ShipHint(SpriteBatch b,int symbol,string text)
    {
        hudMarks??=Helper.ModContent.Load<Texture2D>("assets/map-symbols.png");
        int width=Math.Min((int)Game1.smallFont.MeasureString(text).X+102,Game1.uiViewport.Width-32);
        IClickableMenu.drawTextureBox(b,16,90,width,76,Color.White);
        b.Draw(hudMarks,new Rectangle(35,108,40,40),new Rectangle(symbol*16,0,16,16),Color.White);
        b.DrawString(Game1.smallFont,text,new Vector2(84,115),Game1.textColor,0,Vector2.Zero,
            Math.Min(1,(width-90)/Game1.smallFont.MeasureString(text).X),SpriteEffects.None,1);
    }
    // The Beach and the ship both paint the hull before Stardew applies
    // weather and its lightmap. A post-world overlay would stay bright in rain.
    private void DrawMooring(SpriteBatch b)
    {
        if(!IsPier()||!ConstructionUnlocked)return;
        mooring??=Helper.ModContent.Load<Texture2D>("assets/mooring.png");
        var pier=Game1.GlobalToLocal(Game1.viewport,new Vector2(45*64,35*64));
        if(!ClearBerth(Game1.currentLocation)||!Docked)
        {
            b.Draw(mooring,pier-new Vector2(32,8),new Rectangle(0,0,16,32),Color.White,0,Vector2.Zero,4,SpriteEffects.None,1);
            return;
        }
        var origin=Game1.GlobalToLocal(Game1.viewport,new Vector2(Berth.X*64,Berth.Y*64));
        if(!Built)
        {
            construction??=Helper.ModContent.Load<Texture2D>("assets/construction.png");
            b.Draw(construction,origin,new Rectangle(0,Stage*144,224,144),Color.White,0,Vector2.Zero,4,SpriteEffects.None,1);
            b.Draw(mooring,pier-new Vector2(8,0),new Rectangle(0,0,16,32),Color.White,0,Vector2.Zero,4,SpriteEffects.None,1);
            return;
        }
        DrawBerthedShip(b,origin);
    }

    private void DrawBerthedShip(SpriteBatch b,Vector2 origin)
    {
        hull??=Helper.ModContent.Load<Texture2D>("assets/boat.png");
        mooring??=Helper.ModContent.Load<Texture2D>("assets/mooring.png");
        DrawVessel(b,origin,Color.White);
        b.Draw(mooring,origin+new Vector2(-72,320),new Rectangle(16,2,27,20),Color.White,0,Vector2.Zero,4,SpriteEffects.None,0);
    }

    private void InstallDock(IModHelper helper)
    {
        void RefreshYard()
        {
            RefreshConstructionUnlock();
            AdvanceBuild(Game1.Date.TotalDays);
            AdvanceRefit(Game1.Date.TotalDays);
        }
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>{MigrateBoat();RefreshYard();};
        helper.Events.GameLoop.DayStarted+=(_,_)=>RefreshYard();
        helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{if(Context.IsWorldReady)RefreshConstructionUnlock();};
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsWorldReady||!Game1.displayHUD||Game1.game1.takingMapScreenshot||Game1.activeClickableMenu!=null)return;
            if(IsPier()&&Context.IsPlayerFree&&Built&&Docked&&Near(Gangway)&&ClearBerth(Game1.currentLocation))
            {
                ShipHint(e.SpriteBatch,3,"Walk east onto the gangway to board");
                return;
            }
            if(Game1.currentLocation?.Name==Boat)
            {
                if(Context.IsPlayerFree&&Docked&&Environment.TickCount64<welcomeEnds.Value)
                {
                    DrawChristening(e.SpriteBatch);
                    return;
                }
                if(Context.IsPlayerFree&&Docked&&AtDeckGangway(Game1.player))ShipHint(e.SpriteBatch,3,"Walk west to leave the ship");
                else if(Context.IsPlayerFree&&Game1.player.CurrentTool is not FishingRod {isFishing:true}&&Near(Wheelhouse)&&OnShip(Game1.player))ShipHint(e.SpriteBatch,3,"Enter cabin");
                else if(AtSea(Game1.player))Active.Value?.DrawCurrent(e.SpriteBatch);
                return;
            }
        };
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>welcomeEnds.ResetAllScreens();
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>{TryWalkGangway();WelcomeAboard();};
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree || !e.Button.IsActionButton() || helper.Input.IsSuppressed(e.Button)) return;
            bool offshore=Game1.currentLocation?.Name==Boat;
            if(!offshore && (!IsPier() || !ConstructionUnlocked)) return;
            if(offshore&&Docked&&OnShip(Game1.player)&&AtDeckGangway(Game1.player)&&
                (e.Cursor.GrabTile.ToPoint()==DeckGangway||Game1.player.GetGrabTile().ToPoint()==DeckGangway))
            {helper.Input.Suppress(e.Button);LeaveDockedShip();return;}
            var target=offshore?Wheelhouse:Gangway;
            if(!Near(target)) return;
            if(!target.Contains(e.Cursor.GrabTile.ToPoint()) && !target.Contains(e.Cursor.Tile.ToPoint())
                && !target.Contains(Game1.player.GetGrabTile().ToPoint())) return;
            helper.Input.Suppress(e.Button);
            if(offshore) UseCabin();
            else UsePier();
        };
    }

    // A local christening on the first real boarding, never a modal cutscene
    // which would block a crew vote, warp or another fisher's controls.
    private const string WelcomeKey=Sea.Key+"christening";
    private static readonly StardewModdingAPI.Utilities.PerScreen<long> welcomeEnds=new(()=>0L);
    private void DrawChristening(SpriteBatch b)
    {
        int width=Math.Min(570,Game1.uiViewport.Width-32);
        if(width<180)return;
        int x=(Game1.uiViewport.Width-width)/2;
        IClickableMenu.drawTextureBox(b,x,20,width,108,Color.White);
        DrawVessel(b,hull??=Helper.ModContent.Load<Texture2D>("assets/boat.png"),Flag,new Rectangle(x+17,44,104,56),Color.White);
        void Text(string message,int y,Color color,float size)
        {
            var font=Game1.smallFont;
            size=Math.Min(size,(width-152)/font.MeasureString(message).X);
            b.DrawString(font,message,new Vector2(x+131,y),color,0,Vector2.Zero,size,SpriteEffects.None,1);
        }
        Text("Launch of the Tidefin",37,new Color(29,94,86),1.15f);
        Text("Willy: 'Fair winds, crew. Bring her home full!'",78,Game1.textColor,.92f);
    }
    private static void WelcomeAboard()
    {
        if(!Context.IsWorldReady||Game1.currentLocation?.Name!=Boat||!Docked||Game1.fadeToBlack||
            Game1.locationRequest!=null||!Context.IsPlayerFree||!OnShip(Game1.player)||
            Game1.player.modData.ContainsKey(WelcomeKey)||ReadBuild("launched")<=0)return;
        Game1.player.modData[WelcomeKey]="1";
        Game1.playSound("Ship");
        welcomeEnds.Value=Environment.TickCount64+5500;
    }

    private void TryWalkGangway()
    {
        if(!Context.IsWorldReady||!Context.IsPlayerFree||!Built||Game1.player.UsingTool||Game1.locationRequest!=null||Game1.fadeToBlack)return;
        var f=Game1.player;
        if(IsPier()&&ConstructionUnlocked&&Docked&&f.TilePoint==BoardingTile&&WalkingEast(f))
            UsePier();
        else if(Docked&&OnShip(f)&&AtDeckGangway(f)&&WalkingWest(f))
            LeaveDockedShip();
    }

    private static void MigrateBoat()
    {
        if(!Context.IsMainPlayer)return;
        var data=Game1.MasterPlayer.modData;
        var farmers=Game1.getAllFarmers().ToArray();
        foreach(var farmer in farmers)
        {
            foreach(var key in farmer.modData.Keys.Where(k=>k.StartsWith(Sea.Key+"part")).ToArray())
                if(farmer.modData[key]=="1")data[key]="1";
        }
        // Old saves retain boats with evidence of use from ANY farmer,
        // including offline/non-host fishers. An invitation alone is not a voyage.
        if(!Built && farmers.Any(f=>f.modData.Keys.Any(k=>k==BuiltKey||k.StartsWith(Sea.Key+"part")
            ||k.StartsWith(Sea.Key+"seen")||k.StartsWith(Sea.Key+"net")||k==Sea.Key+"specialty"||k==Sea.Key+"pair")))
            data[BuiltKey]="1";
    }

    private static void UseCabin()
    {
        if(Game1.currentLocation?.Name!=Boat || !Near(Wheelhouse)||!OnShip(Game1.player))return;
        Game1.warpFarmer(Cabin,7,9,0);
    }

    internal static string? DockedExitBlocker()
        =>!Docked?"The Tidefin has already set sail.":!OnShip(Game1.player)?"You are not aboard the Tidefin.":
          Game1.player.UsingTool?"Reel in or finish using your tool first.":
          TransferPending?"Wait for the ship's ledger to settle.":null;

    internal static void LeaveDockedShip()
    {
        if(DockedExitBlocker() is {} blocker){Game1.showRedMessage(blocker);return;}
        if(Game1.activeClickableMenu is Voyage or ShipBinMenu)Game1.exitActiveMenu();
        // Occupancy, not a menu, releases the seat. The host sees the actual
        // shore warp, and will never include a disembarking sailor in a leg.
        Game1.warpFarmer("Beach",PierExit.X,PierExit.Y,3);
    }

    private static bool IsPier()=>Game1.currentLocation?.Name=="Beach" && !Game1.eventUp && !Game1.isFestival()
        && !(Game1.currentSeason=="winter" && Game1.dayOfMonth is >=15 and <=17);
    private static bool Near(Rectangle area)
    {
        area.Inflate(1,1);
        return area.Contains(Game1.player.TilePoint);
    }

    private static bool ClearBerth(GameLocation map)
    {
        if(map.Map.Layers[0].LayerWidth<Berth.Right || map.Map.Layers[0].LayerHeight<Berth.Bottom) return false;
        for(int x=Berth.Left;x<Berth.Right;x++)
        for(int y=Berth.Top;y<Berth.Bottom;y++)
            if(!map.isTileFishable(x,y) || map.objects.ContainsKey(new Vector2(x,y)) ||
               map.Map.GetLayer("Front")?.Tiles[x,y]!=null || map.Map.GetLayer("AlwaysFront")?.Tiles[x,y]!=null)
                return false;
        return true;
    }

    private void UsePier()
    {
        if(!IsPier() || !Near(Gangway) || !ConstructionUnlocked) return;
        if(!ClearBerth(Game1.currentLocation)) { Game1.showRedMessage("Clear the water east of the pier first.");return; }
        Learn("pier");
        if(!Built) { OfferDelivery(); return; }
        Learn("board");
        if(Trip.Area>=0)
        {
            Game1.showRedMessage("The Tidefin is at sea. Wait for it to return.");
            return;
        }
        if(Trip.Includes(Game1.player.UniqueMultiplayerID))return;
        long now=Environment.TickCount64;
        if(now<nextBoardAttempt.Value)return;
        nextBoardAttempt.Value=now+750;
        Send("join");
    }

}
