using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

// Native inventory slots, with expedition cargo instead of the farm shipping list.
internal sealed class ShipBinMenu : IClickableMenu
{
    private InventoryMenu grid=null!;
    private Rectangle undo,cargo,done,frame;
    private int focus=-1,columns,screenW,screenH;
    private Lot? shown;
    private Item? preview;
    private static Lot? Last=>ModEntry.Trip.LastPacked.GetValueOrDefault(Game1.player.UniqueMultiplayerID);
    internal ShipBinMenu()
    {
        Layout();
        Game1.playSound("openChest");
    }
    private void Layout()
    {
        screenW=Game1.uiViewport.Width;screenH=Game1.uiViewport.Height;
        columns=screenW>=836?12:9;
        int rows=36/columns;
        int w=columns*64+60,h=rows*70+296;
        frame=new((screenW-w)/2,(screenH-h)/2,w,h);
        grid=new InventoryMenu(frame.X+30,frame.Y+196,true,Game1.player.Items,Ledger.Sellable,36,rows,verticalGap:2);
        undo=new(frame.Center.X-48,frame.Y+36,96,96);
        cargo=new(frame.X+26,frame.Bottom-78,185,55);
        done=new(frame.Right-150,frame.Bottom-78,124,55);
    }
    internal Point Slot(int slot)=>grid.inventory[slot].bounds.Center;
    internal Point UndoPoint=>undo.Center;
    private void Deposit(int slot,bool one)
    {
        var items=Game1.player.Items;
        if(slot<0||slot>=items.Count||ModEntry.TransferPending)return;
        if(items[slot] is not StardewValley.Object fish||!Ledger.Sellable(fish))return;
        ModEntry.Send("deposit",slot,fish.QualifiedItemId,fish.Quality,one?1:fish.Stack);
    }
    private void Undo()
    {
        if(Last is not {} lot||ModEntry.TransferPending)return;
        if(!Game1.player.couldInventoryAcceptThisItem(ItemRegistry.Create(lot.Id,lot.Count,lot.Quality)))
        {Game1.showRedMessage("Make room in your backpack first.");return;}
        ModEntry.Send("undo",item:lot.Id,quality:lot.Quality,count:lot.Count);
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(done.Contains(x,y)){exitThisMenu();return;}
        if(cargo.Contains(x,y)){Game1.activeClickableMenu=new Ledger(null);return;}
        if(undo.Contains(x,y)){Undo();return;}
        Deposit(grid.getInventoryPositionOfClick(x,y),false);
    }
    public override void receiveRightClick(int x,int y,bool playSound=true)=>Deposit(grid.getInventoryPositionOfClick(x,y),true);
    public override void receiveKeyPress(Keys key)
    {
        if(key==Keys.Escape||Game1.options.doesInputListContain(Game1.options.menuButton,key))exitThisMenu();
        else if(key==Keys.Enter)Deposit(focus,false);
        else if(key==Keys.Z)Undo();
        else if(key is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
            MoveSlot(key==Keys.Left?-1:key==Keys.Right?1:key==Keys.Up?-columns:columns);
    }
    private void MoveSlot(int delta)
    {
        focus=focus<0?0:(focus+36+delta)%36;
        Game1.setMousePosition(Slot(focus).X,Slot(focus).Y);
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch(button)
        {
            case Buttons.DPadLeft: MoveSlot(-1);break;
            case Buttons.DPadRight: MoveSlot(1);break;
            case Buttons.DPadUp: MoveSlot(-columns);break;
            case Buttons.DPadDown: MoveSlot(columns);break;
            case Buttons.A: Deposit(focus,false);break;
            case Buttons.X: Deposit(focus,true);break;
            case Buttons.Y: Undo();break;
            case Buttons.RightShoulder: Game1.activeClickableMenu=new Ledger(null);break;
            case Buttons.B: exitThisMenu();break;
        }
    }
    public override void draw(SpriteBatch b)
    {
        if(screenW!=Game1.uiViewport.Width||screenH!=Game1.uiViewport.Height)Layout();
        int mx=Game1.getMouseX(),my=Game1.getMouseY();
        var trip=ModEntry.Trip;
        void Text(string label,int x,int y,int w,Color color,float size=1)
        {
            var font=Game1.smallFont;
            float z=Math.Min(size,w/Math.Max(1,font.MeasureString(label).X));
            b.DrawString(font,label,new Vector2(x+(w-font.MeasureString(label).X*z)/2,y),color,0,Vector2.Zero,z,SpriteEffects.None,1);
        }
        void Button(Rectangle r,string text)
        {
            drawTextureBox(b,r.X,r.Y,r.Width,r.Height,r.Contains(mx,my)?Color.Wheat:Color.White);
            Text(text,r.X+15,r.Y+14,r.Width-30,Game1.textColor);
        }
        b.Draw(Game1.staminaRect,new Rectangle(0,0,screenW,screenH),Color.Black*.58f);
        drawTextureBox(b,frame.X,frame.Y,frame.Width,frame.Height,Color.White);
        int section=frame.Width/2-100;
        var bin=ItemRegistry.GetDataOrErrorItem("(F)NsTut_DeepWaters_ShipBin");
        b.Draw(bin.GetTexture(),new Rectangle(frame.X+section/2-62,frame.Y+26,64,64),bin.GetSourceRect(),Color.White);
        Text("Ship Bin",frame.X+section/2,frame.Y+39,section/2+18,Game1.textColor,1.25f);
        Text("Sold on return",frame.X+26,frame.Y+97,section,Color.SaddleBrown);
        Text($"{trip.Cargo.Sum(l=>l.Count*l.Price):N0}g",undo.Right+26,frame.Y+42,section,Color.DarkGreen,1.45f);
        Text($"{trip.Cargo.Sum(l=>l.Count)} fish aboard",undo.Right+26,frame.Y+87,section,Game1.textColor);
        b.Draw(Game1.mouseCursors,undo,new Rectangle(293,360,24,24),Color.White);
        if(shown!=Last)
        {
            shown=Last;
            preview=shown==null?null:ItemRegistry.Create(shown.Id,shown.Count,shown.Quality);
        }
        preview?.drawInMenu(b,new Vector2(undo.X+16,undo.Y+16),undo.Contains(mx,my)?1.1f:1);
        Text(ModEntry.TransferPending?"Packing...":preview==null?"Last shipment":"Undo shipment",frame.Center.X-110,frame.Y+138,220,Game1.textColor);
        grid.draw(b);
        Button(cargo,"Crew cargo");Button(done,"Done");
        Text(Game1.options.gamepadControls?"A  Stack    X  One    Y  Undo":"Click a stack or right-click for one",cargo.Right+8,done.Y+16,done.X-cargo.Right-16,Game1.textColor);
        int slot=grid.getInventoryPositionOfClick(mx,my);
        if(slot>=0&&slot<Game1.player.Items.Count&&Game1.player.Items[slot] is StardewValley.Object fish&&Ledger.Sellable(fish))
        {
            b.Draw(Game1.staminaRect,grid.inventory[slot].bounds,Color.White*.16f);
            drawHoverText(b,$"{fish.DisplayName}   x{fish.Stack}\n{fish.sellToStorePrice(Game1.player.UniqueMultiplayerID)*fish.Stack:N0}g on return",Game1.smallFont);
        }
        else if(undo.Contains(mx,my)&&preview!=null)drawHoverText(b,$"Take back {preview.DisplayName} x{preview.Stack}",Game1.smallFont);
        drawMouse(b);
    }
}
