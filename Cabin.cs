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
    private static readonly Rectangle Bunk=new(1,5,3,3), Helm=new(6,4,6,3), Crate=new(14,5,3,3), Mat=new(7,11,4,1);
    private static readonly (Rectangle Area,string Hint)[] Furnishings={
        (Bunk,"Sleep until tomorrow"),(Helm,"Chart table / fishing depth / return to port"),
        (Crate,"Fish hold / sell on return"),(Mat,"Step out onto the deck")
    };
    private static void Interact(Rectangle area)
    {
        if(Game1.currentLocation?.Name!=Cabin||!Near(area)||Active.Value==null)return;
        if(area==Bunk)
        {
            if(Game1.currentLocation.furniture.OfType<BedFurniture>().FirstOrDefault() is not {} bed)return;
            var spot=bed.GetBedSpot();
            Game1.player.setTileLocation(spot.ToVector2());
            Game1.player.isInBed.Value=true;
            Game1.currentLocation.createQuestionDialogue("Sleep aboard the Tidefin until morning?",Game1.currentLocation.createYesNoResponses(),"Sleep");
        }
        else if(area==Crate) Game1.activeClickableMenu=new Ledger(null);
        else if(area==Helm)Active.Value.OpenDeck();
        else if(area==Mat)Game1.warpFarmer(Boat,19,18,2);
    }
    private const string TableId="NsTut_DeepWaters_Helm", HoldId="NsTut_DeepWaters_Hold";
    private static void Furnish(GameLocation room)
    {
        if(room.Name!=Cabin)return;
        if(Context.IsMainPlayer)
        {
            void Place(string id,int x,int y)
            {
                if(room.furniture.Any(f=>f.ItemId==id&&f.TileLocation==new Vector2(x,y)))return;
                var piece=ItemRegistry.Create<Furniture>("(F)"+id);
                piece.InitializeAtTile(new Vector2(x,y));
                piece.modData[Sea.Key+"fixture"]="1";
                room.furniture.Add(piece);
                piece.actionOnPlayerEntryOrPlacement(room,true);
            }
            Place("2502",1,5);
            Place(TableId,6,5);
            Place(HoldId,14,6);
            Place("1737",8,7);
            Place("1755",8,10);
            Place("1294",13,5);
            Place("1443",5,5);
            Place("1366",12,5);
            Place("0",6,8);
            Place("0",12,8);
        }
        foreach(var f in room.furniture)
            if(f.modData.ContainsKey(Sea.Key+"fixture"))f.AllowLocalRemoval=false;
    }
    private void InstallCabin()
    {
        Helper.Events.Content.AssetRequested+=(_,e)=>{
            if(e.NameWithoutLocale.IsEquivalentTo("Data/Furniture"))
                e.Edit(a=>{
                    var items=a.AsDictionary<string,string>().Data;
                    items[TableId]="Tidefin Helm/decor/6 4/6 2/1/0/2/Chart Table/0/Mods_NsTut_DeepWaters_Helm";
                    items[HoldId]="Tidefin Hold/decor/3 3/3 2/1/0/2/Fish Hold/0/Mods_NsTut_DeepWaters_Hold";
                });
            foreach(var name in new[]{"Helm","Hold"})
                if(e.NameWithoutLocale.IsEquivalentTo("Mods_NsTut_DeepWaters_"+name))
                    e.LoadFromModFile<Texture2D>("assets/"+name.ToLowerInvariant()+".png",StardewModdingAPI.Events.AssetLoadPriority.Exclusive);
        };
        Helper.Events.GameLoop.DayStarted+=(_,_)=>{if(Context.IsMainPlayer)Furnish(Game1.getLocationFromName(Cabin));};
        Helper.Events.Player.Warped+=(_,e)=>{if(e.IsLocalPlayer)Furnish(e.NewLocation);};
        Helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{
            if(Context.IsWorldReady&&Game1.currentLocation?.Name==Cabin)Furnish(Game1.currentLocation);
        };
        Helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree||Game1.currentLocation?.Name!=Cabin||!e.Button.IsActionButton()||Helper.Input.IsSuppressed(e.Button))return;
            foreach(var (area,_) in Furnishings)
                if(Near(area)&&(area.Contains(e.Cursor.Tile.ToPoint())||area.Contains(e.Cursor.GrabTile.ToPoint())||area.Contains(Game1.player.GetGrabTile().ToPoint())))
                {Helper.Input.Suppress(e.Button);Interact(area);return;}
        };
        Helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsPlayerFree||Game1.currentLocation?.Name!=Cabin)return;
            var hint=Furnishings.FirstOrDefault(p=>Near(p.Area)).Hint??"Bed on the left   /   Chart table   /   Fish hold on the right";
            IClickableMenu.drawHoverText(e.SpriteBatch,hint,Game1.smallFont,overrideX:12,overrideY:90);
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
