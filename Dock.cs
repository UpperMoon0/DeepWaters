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
    private const string DockNotice=Sea.Key+"pierNotice";
    private static readonly Rectangle Berth=new(46,30,14,9);
    private static readonly Rectangle Gangway=new(44,35,4,1);
    private static readonly Rectangle Wheelhouse=new(18,16,4,2);
    private Texture2D? hull,mooring,construction;
    private Texture2D Flag => flag??=Helper.ModContent.Load<Texture2D>("assets/pennant.png");
    private Texture2D? flag;
    private static bool Built => Game1.player.modData.ContainsKey(BuiltKey);

    private void InstallDock(IModHelper helper)
    {
        helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{
            if(!Context.IsPlayerFree || api.GetLevel("Fishing")<10) return;
            var data=Game1.player.modData;
            if(data.ContainsKey(DockNotice)) return;
            MigrateBoat();
            data[DockNotice]="1";
            Game1.addHUDMessage(new HUDMessage(Built?"The Tidefin is moored east of Willy's shop.":
                "Willy: Check the anchor sign at the east end of my pier to build a boat.",2));
        };
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>{MigrateBoat(); AdvanceBuild(Game1.Date.TotalDays);};
        helper.Events.GameLoop.DayStarted+=(_,_)=>AdvanceBuild(Game1.Date.TotalDays);
        helper.Events.Display.RenderedWorld+=DrawMooring;
        void DrawMooring(object? sender, StardewModdingAPI.Events.RenderedWorldEventArgs e)
        {
            if(!Context.IsWorldReady) return;
            if(Game1.currentLocation.Name==Boat)
            {
                // The offshore map places the hull at tile (17, 13).
                var pos=Game1.GlobalToLocal(Game1.viewport,new Vector2(17*64,13*64));
                Pennant.Draw(e.SpriteBatch,Flag,new Rectangle((int)pos.X,(int)pos.Y,224*4,144*4),Color.White);
                return;
            }
            if(!IsPier() || api.GetLevel("Fishing")<10) return;
            mooring??=helper.ModContent.Load<Texture2D>("assets/mooring.png");
            var b=e.SpriteBatch;
            var pier=Game1.GlobalToLocal(Game1.viewport,new Vector2(45*64,35*64));
            if(!ClearBerth(Game1.currentLocation))
            {
                b.Draw(mooring,pier-new Vector2(32,8),new Rectangle(0,0,16,32),Color.White,0,Vector2.Zero,4,SpriteEffects.None,1);
                return;
            }
            hull??=helper.ModContent.Load<Texture2D>("assets/boat.png");
            Vector2 origin=Game1.GlobalToLocal(Game1.viewport,new Vector2(Berth.X*64,Berth.Y*64));
            var tint=Game1.isDarkOut(Game1.currentLocation)?new Color(173,183,224):Color.White;
            if(!Built)
            {
                construction??=helper.ModContent.Load<Texture2D>("assets/construction.png");
                b.Draw(construction,origin,new Rectangle(0,Stage*144,224,144),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
                b.Draw(mooring,pier-new Vector2(32,8),new Rectangle(0,0,16,32),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
                return;
            }
            b.Draw(hull,origin,null,tint,0,Vector2.Zero,4,SpriteEffects.None,1);
            Pennant.Draw(b,Flag,new Rectangle((int)origin.X,(int)origin.Y,hull.Width*4,hull.Height*4),tint);
            b.Draw(mooring,pier-new Vector2(8,0),new Rectangle(16,2,27,20),tint,0,Vector2.Zero,4,SpriteEffects.None,1);
        }
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsPlayerFree) return;
            string? text=null;
            if(Game1.currentLocation.Name==Boat)
                text=Near(Wheelhouse)?"Use the cabin door for navigation or to go ashore":
                    "Use the cabin door to sail or return   |   "+Active.Value?.Status;
            else if(IsPier() && Near(Gangway) && api.GetLevel("Fishing")>=10)
                text=!ClearBerth(Game1.currentLocation)?"Berth blocked. Clear the water east of the pier.":
                    !Built ? (Pending ? $"{Steps[Stage].Name} ready tomorrow" : $"Anchor sign: {Steps[Stage].Name} ({Stage+1}/4)") :
                    api.GetLevel("Fishing")<11?"Sail at Fishing level 11":"Use the gangplank to board the Tidefin";
            if(text!=null) IClickableMenu.drawHoverText(e.SpriteBatch,text,Game1.smallFont,overrideX:12,overrideY:90);
        };
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree || !e.Button.IsActionButton() || helper.Input.IsSuppressed(e.Button)) return;
            bool offshore=Game1.currentLocation.Name==Boat;
            if(!offshore && (!IsPier() || api.GetLevel("Fishing")<10)) return;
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
        var data=Game1.player.modData;
        // Old saves retain boats with evidence of use. An invitation alone is not a voyage.
        if(!Built && data.Keys.Any(k=>k.StartsWith(Sea.Key+"part") || k.StartsWith(Sea.Key+"seen")
            || k.StartsWith(Sea.Key+"net") || k==Sea.Key+"specialty" || k==Sea.Key+"pair"))
            data[BuiltKey]="1";
    }

    private static void UseCabin()
    {
        if(Game1.currentLocation.Name!=Boat || !Near(Wheelhouse)) return;
        if(Active.Value is { } trip) trip.OpenDeck();
        else Game1.warpFarmer("Beach",43,35,1);
    }

    private static bool IsPier()=>Game1.currentLocation.Name=="Beach" && !Game1.eventUp && !Game1.isFestival()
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
        if(!IsPier() || !Near(Gangway) || api.GetLevel("Fishing")<10) return;
        if(!ClearBerth(Game1.currentLocation)) { Game1.showRedMessage("Clear the water east of the pier first.");return; }
        if(!Built) { OfferDelivery(); return; }
        if(api.GetLevel("Fishing")<11) { Game1.showRedMessage("Reach Fishing level 11 to sail.");return; }
        if(!Game1.player.Items.Any(i=>i is FishingRod)) { Game1.showRedMessage("Bring a fishing rod to board.");return; }
        (Active.Value=new Voyage(api,Helper)).OpenDeck();
    }

}
