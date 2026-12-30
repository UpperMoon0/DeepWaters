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
    private void InstallDock(IModHelper helper)
    {
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>{MigrateBoat(); RefreshConstructionUnlock(); AdvanceBuild(Game1.Date.TotalDays);};
        helper.Events.GameLoop.DayStarted+=(_,_)=>{RefreshConstructionUnlock(); AdvanceBuild(Game1.Date.TotalDays);};
        helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{if(Context.IsWorldReady)RefreshConstructionUnlock();};
        helper.Events.Display.RenderedWorld+=DrawMooring;
        void DrawMooring(object? sender, StardewModdingAPI.Events.RenderedWorldEventArgs e)
        {
            if(!Context.IsWorldReady) return;
            if(!IsPier() || !ConstructionUnlocked) return;
            mooring??=helper.ModContent.Load<Texture2D>("assets/mooring.png");
            var b=e.SpriteBatch;
            var pier=Game1.GlobalToLocal(Game1.viewport,new Vector2(45*64,35*64));
            if(!ClearBerth(Game1.currentLocation)||(Trip.Crew.Count>0&&Trip.Area>=0))
            {
                b.Draw(mooring,pier-new Vector2(32,8),new Rectangle(0,0,16,32),Color.White,0,Vector2.Zero,4,SpriteEffects.None,1);
                return;
            }
            hull??=helper.ModContent.Load<Texture2D>("assets/boat.png");
            Vector2 origin=Game1.GlobalToLocal(Game1.viewport,new Vector2(Berth.X*64,Berth.Y*64));
            var tint=BoatTint;
            if(!Built)
            {
                construction??=helper.ModContent.Load<Texture2D>("assets/construction.png");
                b.Draw(construction,origin,new Rectangle(0,Stage*144,224,144),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
                b.Draw(mooring,pier-new Vector2(32,8),new Rectangle(0,0,16,32),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
                return;
            }
            DrawVessel(b,origin+new Vector2(0,Heave/2),tint);
            b.Draw(mooring,pier-new Vector2(8,0),new Rectangle(16,2,27,20),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
        }
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsWorldReady||!Game1.displayHUD||Game1.game1.takingMapScreenshot||Game1.activeClickableMenu!=null)return;
            if(Game1.currentLocation?.Name==Boat)
            {
                if(Context.IsPlayerFree&&Near(Wheelhouse))ShipHint(e.SpriteBatch,3,AtSea(Game1.player)?"Enter cabin":"Ship menu");
                else if(AtSea(Game1.player))Active.Value?.DrawCurrent(e.SpriteBatch);
                return;
            }
        };
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree || !e.Button.IsActionButton() || helper.Input.IsSuppressed(e.Button)) return;
            bool offshore=Game1.currentLocation?.Name==Boat;
            if(!offshore && (!IsPier() || !ConstructionUnlocked)) return;
            var target=offshore?Wheelhouse:Gangway;
            if(!Near(target)) return;
            if(!target.Contains(e.Cursor.GrabTile.ToPoint()) && !target.Contains(e.Cursor.Tile.ToPoint())
                && !target.Contains(Game1.player.GetGrabTile().ToPoint())) return;
            helper.Input.Suppress(e.Button);
            if(offshore) UseCabin();
            else UsePier();
        };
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
        if(Game1.currentLocation?.Name!=Boat || !Near(Wheelhouse)) return;
        if(Active.Value!=null&&AtSea(Game1.player))Game1.warpFarmer(Cabin,7,9,0);
        else if(Active.Value!=null&&Trip.Includes(Game1.player.UniqueMultiplayerID))Active.Value.OpenChart();
        else Game1.warpFarmer("Beach",43,35,1);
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
        if(Trip.Includes(Game1.player.UniqueMultiplayerID))Active.Value?.OpenChart();
        else Send("join");
    }

}
