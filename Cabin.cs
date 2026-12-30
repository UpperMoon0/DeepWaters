using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewModdingAPI;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private const string Furnished=Sea.Key+"furnished",Station=Sea.Key+"station";
    private static readonly Rectangle Helm=new(6,5,2,2);
    private const string BinId="NsTut_DeepWaters_ShipBin", BinTexture="Mods_NsTut_DeepWaters_ShipBin";
    private static Rectangle BinArea(Furniture bin)=>new((int)bin.TileLocation.X,(int)bin.TileLocation.Y,2,1);
    private static IEnumerable<Rectangle> Bins(GameLocation room)=>room.furniture.Where(f=>f.ItemId==BinId).Select(BinArea);
    private static bool AtBin(Farmer farmer)=>farmer.currentLocation is {Name:Cabin} room&&Bins(room).Any(area=>Close(farmer,area));

    // Both the placement preview and the final furniture placement call this check.
    private static bool CabinOnly(Furniture __instance,GameLocation location,ref int __result)
    {
        if(__instance.ItemId!=BinId||location.Name==Cabin)return true;
        __result=1;
        return false;
    }

    private static bool BlockTableDisplay(Item dropInItem,ref bool __result)
    {
        if(dropInItem is not Furniture {ItemId:BinId})return true;
        __result=false;
        return false;
    }

    private static Rectangle Bunk=>Game1.currentLocation.furniture.OfType<BedFurniture>().FirstOrDefault() is {} bed
        ?new((int)bed.TileLocation.X,(int)bed.TileLocation.Y,bed.getTilesWide(),bed.getTilesHigh()):Rectangle.Empty;

    private static void DrawBinShadow(Furniture __instance,SpriteBatch spriteBatch,float alpha)
    {
        if(!Furniture.isDrawingLocationFurniture||__instance.ItemId!=BinId||__instance.isTemporarilyInvisible)return;
        var box=__instance.GetBoundingBox();
        var foot=Game1.GlobalToLocal(Game1.viewport,new Vector2(box.Center.X,box.Bottom-8)).ToPoint();
        // Sit above rugs and below the furniture, anchored to the collision footprint.
        float layer=(box.Bottom-12)/10000f;
        spriteBatch.Draw(Game1.shadowTexture,new Rectangle(foot.X-84,foot.Y-24,168,48),
            null,Color.White*alpha,0f,Vector2.Zero,SpriteEffects.None,layer);
        spriteBatch.Draw(Game1.staminaRect,new Rectangle(foot.X-60,foot.Y,120,12),
            null,new Color(48,20,30)*(.38f*alpha),0f,Vector2.Zero,SpriteEffects.None,layer);
    }

    private static void Interact(Rectangle area)
    {
        var room=Game1.currentLocation;
        if(room?.Name!=Cabin||area.IsEmpty||!Near(area)||Active.Value==null)return;
        if(area==Helm)Active.Value.OpenChart();
        else if(Bins(room).Contains(area))Game1.activeClickableMenu=new Ledger(null);
        else if(room.furniture.OfType<BedFurniture>().FirstOrDefault(b=>b.TileLocation==area.Location.ToVector2()) is {} bed)
        {
            Game1.player.setTileLocation(bed.GetBedSpot().ToVector2());
            Game1.player.isInBed.Value=true;
            room.createQuestionDialogue("Sleep aboard the Tidefin until morning?",room.createYesNoResponses(),"Sleep");
        }
    }

    private static void Furnish(GameLocation room)
    {
        if(room.Name!=Cabin||!Context.IsMainPlayer)return;
        if(room.modData.ContainsKey(Furnished))
        {
            // Only convert the old marked chest. Its absence never triggers a refill.
            var oldTile=new Vector2(11,7);
            if(room.objects.TryGetValue(oldTile,out var obj)&&obj is Chest chest&&
                chest.modData.TryGetValue(Station,out var tag)&&tag=="hold"&&!chest.Items.Any(i=>i!=null))
            {
                var bin=ItemRegistry.Create<Furniture>("(F)"+BinId);
                room.objects.Remove(oldTile);
                var spots=from y in Enumerable.Range(4,7) from x in Enumerable.Range(1,11)
                          let tile=new Vector2(x,y) orderby Vector2.DistanceSquared(tile,oldTile)
                          where bin.canBePlacedHere(room,tile) select tile;
                var spot=spots.FirstOrDefault();
                if(spot==Vector2.Zero)
                    Game1.createItemDebris(bin,oldTile*64,2,room);
                else Place(BinId,(int)spot.X,(int)spot.Y);
            }
            return;
        }
        // Retire only fixtures placed by the old cabin. Never refill empty tiles.
        var legacy=room.furniture.Where(f=>f.modData.ContainsKey(Sea.Key+"fixture")).ToList();
        bool upgrade=legacy.Count!=0;
        foreach(var f in legacy)
        {
            room.furniture.Remove(f);
            f.performRemoveAction();
        }
        Furniture Place(string id,int x,int y,int turns=0)
        {
            var piece=ItemRegistry.Create<Furniture>("(F)"+id);
            piece.InitializeAtTile(new Vector2(x,y));
            for(int i=0;i<turns;i++)piece.rotate();
            room.furniture.Add(piece);
            piece.actionOnPlayerEntryOrPlacement(room,true);
            return piece;
        }
        if(!upgrade||legacy.Any(f=>f is BedFurniture))Place("2502",1,6);
        var table=Place("1120",Helm.X,Helm.Y);
        table.SetHeldObject(ItemRegistry.Create<Furniture>("(F)1367"));
        table.modData[Station]="helm";
        Place(BinId,11,7);
        Place("1673",2,1);
        Place("1673",10,1);
        Place("1676",6,1);
        Place("1675",4,1);
        Place("1283",11,4);
        Place("1443",4,4);
        Place("1294",1,4);
        Place("1737",6,7);
        Place("0",5,5,1);
        Place("0",8,5,3);
        room.modData[Furnished]="1";
    }

    private static bool KeepStation(StardewValley.Object __instance,ref bool __result)
    {
        if(!__instance.modData.ContainsKey(Station))return true;
        __result=false;
        return false;
    }

    private void InstallCabin()
    {
        Helper.Events.Content.AssetRequested+=(_,e)=>{
            if(e.NameWithoutLocale.IsEquivalentTo(BinTexture))
                e.LoadFromModFile<Texture2D>("assets/ship-bin.png",StardewModdingAPI.Events.AssetLoadPriority.Exclusive);
            if(e.NameWithoutLocale.IsEquivalentTo("Data/Furniture"))
                e.Edit(a=>a.AsDictionary<string,string>().Data[BinId]=
                    $"Tidefin Ship Bin/decor/2 2/2 1/1/0/0/Ship Bin/0/{BinTexture}");
        };
        var harmony=new HarmonyLib.Harmony(ModManifest.UniqueID);
        void Guard(string method,string prefix)=>harmony.Patch(HarmonyLib.AccessTools.Method(typeof(Furniture),method),
            prefix:new HarmonyLib.HarmonyMethod(typeof(ModEntry),prefix));
        harmony.Patch(HarmonyLib.AccessTools.Method(typeof(Furniture),nameof(Furniture.draw),
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyLib.HarmonyMethod(typeof(ModEntry),nameof(DrawBinShadow)));
        Guard(nameof(Furniture.clicked),nameof(KeepStation));
        Guard(nameof(Furniture.canBeRemoved),nameof(KeepStation));
        Guard(nameof(Furniture.GetAdditionalFurniturePlacementStatus),nameof(CabinOnly));
        Guard(nameof(Furniture.performObjectDropInAction),nameof(BlockTableDisplay));
        Helper.Events.GameLoop.DayStarted+=(_,_)=>{
            if(Context.IsMainPlayer)Furnish(Game1.getLocationFromName(Cabin));
        };
        Helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree||Game1.currentLocation?.Name!=Cabin||!e.Button.IsActionButton()||Helper.Input.IsSuppressed(e.Button))return;
            var tile=e.Button==SButton.MouseRight?e.Cursor.Tile.ToPoint():Game1.player.GetGrabTile().ToPoint();
            foreach(var area in Bins(Game1.currentLocation).Append(Helm).Append(Bunk))
                if(!area.IsEmpty&&Near(area)&&area.Contains(tile))
                {Helper.Input.Suppress(e.Button);Interact(area);return;}
        };
        Helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsPlayerFree||Game1.currentLocation?.Name!=Cabin)return;
            string? hint=Near(Helm)?"Model ship   /   Navigation and return":AtBin(Game1.player)?"Ship Bin   /   Sell fish on return":null;
            if(hint!=null)IClickableMenu.drawHoverText(e.SpriteBatch,hint,Game1.smallFont,overrideX:12,overrideY:90);
        };
    }
}

internal sealed class Ledger : IClickableMenu
{
    private readonly Expedition? report;
    private int page;
    private const int Rows=6;
    private readonly List<(int Slot,Lot Sale)> rows=new();
    private float scale;
    private int left,top;
    private bool packed;
    private readonly Dictionary<(string,int),Item> icons=new();
    private Expedition Trip=>report??ModEntry.Trip;
    private bool Packing=>report==null&&!packed;
    internal static bool Sellable(Item? item)=>item is StardewValley.Object obj&&obj.Category==-4&&obj.canBeShipped();
    internal Ledger(Expedition? report)
    {
        this.report=report;
        if(report!=null)Game1.playSound("money");
        if(report!=null)exitFunction=()=>ModEntry.Send("ack",item:report.Id);
        Refresh();
    }
    private void Refresh()
    {
        scale=Math.Min(1.2f,Math.Min(Game1.uiViewport.Width/840f,Game1.uiViewport.Height/610f));
        left=(Game1.uiViewport.Width-(int)(820*scale))/2;
        top=(Game1.uiViewport.Height-(int)(590*scale))/2;
        rows.Clear();
        if(Packing)
        {
            var p=Game1.player;
            for(int slot=0;slot<p.Items.Count;slot++)
                if(p.Items[slot] is StardewValley.Object fish&&Sellable(fish))
                    rows.Add((slot,new(p.UniqueMultiplayerID,fish.QualifiedItemId,fish.Quality,fish.Stack,fish.sellToStorePrice(p.UniqueMultiplayerID))));
        }
        else foreach(var l in Trip.Cargo)rows.Add((-1,l));
        page=Math.Clamp(page,0,Math.Max(0,(rows.Count-1)/Rows));
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        int u=(int)((x-left)/scale),v=(int)((y-top)/scale);
        if(v>=508&&v<566)
        {
            if(u>=654&&u<=794)exitThisMenu();
            else if(u>=30&&u<=222&&report==null){packed=!packed;page=0;}
            else if(u>=294&&u<362)page--;
            else if(u>=462&&u<528)page++;
            Refresh();
            return;
        }
        if(!Packing||u<36||u>784||v<118||v>=118+Rows*54)return;
        int i=page*Rows+(v-118)/54;
        if(i>=rows.Count)return;
        var (slot,l)=rows[i];
        ModEntry.Send("deposit",slot,l.Id,l.Quality,l.Count);
        Refresh();
    }
    public override void receiveScrollWheelAction(int direction){page-=Math.Sign(direction);Refresh();}
    public override void receiveKeyPress(Keys key)
    {
        if(key is Keys.Escape or Keys.Enter)exitThisMenu();
        else if(key==Keys.Left)page--;
        else if(key==Keys.Right)page++;
        Refresh();
    }
    public override void draw(SpriteBatch b)
    {
        Refresh();
        Rectangle R(int x,int y,int w,int h)=>new(left+(int)(x*scale),top+(int)(y*scale),(int)(w*scale),(int)(h*scale));
        void Text(string s,int x,int y,int width,float size=1f,Color? color=null)
        {
            float zoom=scale*Math.Min(size,width/Math.Max(1,Game1.smallFont.MeasureString(s).X));
            b.DrawString(Game1.smallFont,s,R(x,y,0,0).Location.ToVector2(),color??Game1.textColor,0,Vector2.Zero,zoom,SpriteEffects.None,1);
        }
        void Button(string s,int x,int w)
        {
            var box=R(x,510,w,48);
            drawTextureBox(b,box.X,box.Y,box.Width,box.Height,Color.Wheat);
            Text(s,x+14,520,w-28);
        }
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.63f);
        var panel=R(0,0,820,590);
        drawTextureBox(b,panel.X,panel.Y,panel.Width,panel.Height,Color.White);
        var trip=Trip;
        int total=trip.Cargo.Sum(l=>l.Count*l.Price);
        int days=report?.Days??Math.Max(1,Game1.Date.TotalDays-trip.Started+1);
        int mine=trip.Cargo.Where(l=>l.Owner==Game1.player.UniqueMultiplayerID).Sum(l=>l.Count*l.Price);
        Text(report!=null?"Tidefin   /   Expedition earnings":Packing?"Fish hold   /   Backpack":"Fish hold   /   Crew cargo",42,30,540,1.32f);
        Text($"{days} day{(days==1?"":"s")}   /   {trip.Crew.Count} crew",610,34,170);
        Text(Packing?"Select a stack to pack it for sale. Packed fish stay in the hold until port.":
            "Catch",43,77,735);
        if(!Packing)
        {
            Text("Quality",304,77,90);
            Text("Fisher",405,77,130);
            Text("Qty",549,77,68);
            Text(report==null?"Value at port":"Sale price",638,77,142);
        }
        if(rows.Count==0)Text(Packing?"No shippable fish in your backpack.":"The hold is empty.",60,220,680,1.1f);
        for(int j=0;j<Rows&&page*Rows+j<rows.Count;j++)
        {
            var lot=rows[page*Rows+j].Sale;
            int y=118+j*54;
            var rect=R(35,y,750,52);
            bool hover=Packing&&rect.Contains(Game1.getMouseX(),Game1.getMouseY());
            b.Draw(Game1.staminaRect,rect,hover?Color.Goldenrod*.45f:Color.SaddleBrown*(j%2==0?.11f:.05f));
            if(!icons.TryGetValue((lot.Id,lot.Quality),out var item))
                icons[(lot.Id,lot.Quality)]=item=ItemRegistry.Create(lot.Id,1,lot.Quality);
            item.drawInMenu(b,R(43,y+1,0,0).Location.ToVector2(),.76f*scale,1,1,StackDrawType.Hide,Color.White,false);
            Text(item.DisplayName,104,y+10,193);
            Text(lot.Quality switch {1=>"Silver",2=>"Gold",4=>"Iridium",_=>"Normal"},304,y+10,90);
            Text(Packing?"Pack stack":Game1.getAllFarmers().FirstOrDefault(p=>p.UniqueMultiplayerID==lot.Owner)?.Name??"Crew",405,y+10,132);
            Text($"x{lot.Count}",549,y+10,76);
            Text($"{lot.Price*lot.Count:N0}g",638,y+10,142);
        }
        Text($"Total   {total:N0}g",45,455,355,1.25f,Color.DarkGreen);
        Text((report?.Separate??Game1.player.useSeparateWallets)?$"Your share   {mine:N0}g":$"Shared wallet   /   {trip.Cargo.Sum(l=>l.Count)} fish",432,457,350);
        if(report==null)Button(packed?"Backpack":"View cargo",34,186);
        if(rows.Count>Rows){Button("<",298,60);Text($"{page+1} / {(rows.Count+Rows-1)/Rows}",370,520,85);Button(">",465,60);}
        Button(report==null?"Close":"Done",655,130);
        drawMouse(b);
    }
}
