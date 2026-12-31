using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

// The ledger owns cargo. These slots are a view of the local fisher's lots.
internal sealed class ShipBinMenu : IClickableMenu
{
    private const int Columns=12,Visible=4,Cell=64,Width=880,Height=734;
    private readonly List<Lot> lots=new();
    private readonly Dictionary<(string,int),Item> items=new();
    private int left,top,first,focus=-1,grab=-1;
    private float scale;
    private int Rows=>Math.Max(10,(lots.Count+Columns-1)/Columns);
    private int MaxFirst=>Rows-Visible;
    private Rectangle R(int x,int y,int w,int h)=>new(left+(int)(x*scale),top+(int)(y*scale),(int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale));
    private Rectangle Track=>R(820,96,28,256);
    private Rectangle Thumb
    {
        get
        {
            int h=Math.Max(28,Track.Height*Visible/Rows);
            return new(Track.X,Track.Y+(Track.Height-h)*first/MaxFirst,Track.Width,h);
        }
    }
    private Rectangle Done=>R(706,643,136,60);
    private Rectangle Cargo=>R(36,643,172,60);
    private Rectangle CellAt(int n,bool pack)=>R(36+n%Columns*Cell,(pack?426:96)+n/Columns*Cell,Cell,Cell);
    internal Point Slot(int n)=>CellAt(n,true).Center;
    internal Point Stored(int n)=>CellAt(n,false).Center;
    internal ShipBinMenu(){ModEntry.Learn("bin");Refresh();Game1.playSound("openChest");}
    private void Refresh()
    {
        scale=Math.Min(1.15f,Math.Min(Game1.uiViewport.Width/(Width+16f),Game1.uiViewport.Height/(Height+16f)));
        left=(Game1.uiViewport.Width-(int)(Width*scale))/2;
        top=(Game1.uiViewport.Height-(int)(Height*scale))/2;
        lots.Clear();
        foreach(var lot in ModEntry.Trip.Cargo)
        {
            if(lot.Owner!=Game1.player.UniqueMultiplayerID)continue;
            for(int n=lot.Count;n>0;n-=999)lots.Add(lot with {Count=Math.Min(n,999)});
        }
        first=Math.Clamp(first,0,MaxFirst);
    }
    private Item Preview(Lot lot)
    {
        var key=(lot.Id,lot.Quality);
        if(!items.TryGetValue(key,out var item))items[key]=item=ItemRegistry.Create(lot.Id,1,lot.Quality);
        item.Stack=lot.Count;
        return item;
    }
    private void Transfer(int slot,bool pack,bool one)
    {
        if(!ModEntry.CanUseShipBin(Game1.player)||ModEntry.TransferPending||slot<0)return;
        var player=Game1.player;
        if(pack)
        {
            if(slot>=player.Items.Count||player.Items[slot] is not StardewValley.Object fish||!Ledger.Sellable(fish))return;
            ModEntry.Send("deposit",slot,fish.QualifiedItemId,fish.Quality,one?1:fish.Stack);
        }
        else
        {
            if(slot>=lots.Count)return;
            var lot=lots[slot];
            int count=one?1:lot.Count;
            if(!player.couldInventoryAcceptThisItem(ItemRegistry.Create(lot.Id,count,lot.Quality)))
            {Game1.showRedMessage("Make room in your backpack first.");return;}
            ModEntry.Send("withdraw",lot.Price,lot.Id,lot.Quality,count);
        }
        Refresh();
    }
    private void Click(int x,int y,bool one)
    {
        for(int n=0;n<Columns*Visible;n++)
        {
            if(CellAt(n,false).Contains(x,y)){Transfer(first*Columns+n,false,one);return;}
            if(n<36&&CellAt(n,true).Contains(x,y)){Transfer(n,true,one);return;}
        }
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(Done.Contains(x,y)){exitThisMenu();return;}
        if(Cargo.Contains(x,y)){if(ModEntry.CanUseShipBin(Game1.player))Game1.activeClickableMenu=new Ledger(null);return;}
        if(Thumb.Contains(x,y)){grab=y-Thumb.Y;return;}
        if(Track.Contains(x,y)){Scroll(y<Thumb.Y?-Visible:Visible);return;}
        Click(x,y,false);
    }
    public override void receiveRightClick(int x,int y,bool playSound=true)=>Click(x,y,true);
    private void Scroll(int rows){first=Math.Clamp(first+rows,0,MaxFirst);focus=-1;}
    public override void receiveScrollWheelAction(int direction)=>Scroll(-Math.Sign(direction));
    public override void leftClickHeld(int x,int y)
    {
        if(grab>=0)first=Math.Clamp((int)Math.Round((y-Track.Y-grab)*(double)MaxFirst/Math.Max(1,Track.Height-Thumb.Height)),0,MaxFirst);
    }
    public override void releaseLeftClick(int x,int y)=>grab=-1;
    private void Move(int delta)
    {
        int end=Rows*Columns;
        if(focus<0)focus=delta==-Columns?first*Columns:end;
        else if(focus>=end&&focus<end+Columns&&delta==-Columns)focus=first*Columns+focus-end;
        else focus=Math.Clamp(focus+delta,0,end+35);
        bool pack=focus>=end;
        if(!pack)first=Math.Clamp(Math.Clamp(first,focus/Columns-Visible+1,focus/Columns),0,MaxFirst);
        var pt=CellAt(focus-(pack?end:first*Columns),pack).Center;
        Game1.setMousePosition(pt.X,pt.Y);
    }
    private void Take(bool one)
    {
        var pt=new Point(Game1.getMouseX(),Game1.getMouseY());
        Click(pt.X,pt.Y,one);
    }
    private void Undo()
    {
        if(!ModEntry.CanUseShipBin(Game1.player)||ModEntry.Trip.LastPacked.GetValueOrDefault(Game1.player.UniqueMultiplayerID) is not {} lot||ModEntry.TransferPending)return;
        if(!Game1.player.couldInventoryAcceptThisItem(Preview(lot))){Game1.showRedMessage("Make room in your backpack first.");return;}
        ModEntry.Send("undo",item:lot.Id,quality:lot.Quality,count:lot.Count);
        Refresh();
    }
    public override void receiveKeyPress(Keys key)
    {
        if(key==Keys.Escape||Game1.options.doesInputListContain(Game1.options.menuButton,key))exitThisMenu();
        else if(key==Keys.Enter)Take(false);
        else if(key==Keys.Z)Undo();
        else if(key is Keys.PageUp or Keys.PageDown)Scroll(key==Keys.PageUp?-Visible:Visible);
        else if(key is Keys.Left or Keys.Right or Keys.Up or Keys.Down)Move(key==Keys.Left?-1:key==Keys.Right?1:key==Keys.Up?-Columns:Columns);
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch(button)
        {
            case Buttons.DPadLeft:Move(-1);break;
            case Buttons.DPadRight:Move(1);break;
            case Buttons.DPadUp:Move(-Columns);break;
            case Buttons.DPadDown:Move(Columns);break;
            case Buttons.A:Take(false);break;
            case Buttons.X:Take(true);break;
            case Buttons.Y:Undo();break;
            case Buttons.LeftShoulder:Scroll(-Visible);break;
            case Buttons.RightShoulder:Scroll(Visible);break;
            case Buttons.Back:if(ModEntry.CanUseShipBin(Game1.player))Game1.activeClickableMenu=new Ledger(null);break;
            case Buttons.B:exitThisMenu();break;
        }
    }
    public override void draw(SpriteBatch b)
    {
        Refresh();
        var mouse=new Point(Game1.getMouseX(),Game1.getMouseY());
        void Text(string s,int x,int y,int width,float size=1,Color? tint=null)
        {
            float zoom=scale*Math.Min(size,width/Math.Max(1,Game1.smallFont.MeasureString(s).X));
            b.DrawString(Game1.smallFont,s,R(x,y,1,1).Location.ToVector2(),tint??Game1.textColor,0,Vector2.Zero,zoom,SpriteEffects.None,1);
        }
        void Panel(Rectangle r,Color c)=>drawTextureBox(b,r.X,r.Y,r.Width,r.Height,c);
        void Button(Rectangle r,string label,int x,int width)
        {
            Panel(r,r.Contains(mouse)?Color.White:Color.Wheat);
            Text(label,x,660,width);
        }
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.6f);
        Panel(R(0,0,Width,Height),Color.White);
        var bin=ItemRegistry.GetDataOrErrorItem("(F)NsTut_DeepWaters_ShipBin");
        b.Draw(bin.GetTexture(),R(34,15,70,70),bin.GetSourceRect(),Color.White);
        Text("Ship Bin",116,33,176,1.3f);
        Text("Sells on return or last exit",288,21,328);
        Text("+25% on all fish",288,49,310,1,Color.DarkGreen);
        Text($"{lots.Sum(l=>l.Count*l.Price):N0}g",630,33,200,1.25f,Color.DarkGreen);
        Text("Backpack",39,375,195,1.12f);
        Text(ModEntry.TransferPending?"Transferring...":$"{lots.Count} / {Rows*Columns} slots",570,377,234);
        string? tip=null;
        void DrawCell(int n,bool pack)
        {
            var r=CellAt(n,pack);
            int slot=n+(pack?0:first*Columns);
            bool unlocked=!pack||slot<Game1.player.Items.Count;
            bool hot=r.Contains(mouse);
            b.Draw(Game1.menuTexture,r,Game1.getSourceRectForStandardTileSheet(Game1.menuTexture,10),unlocked?Color.White:Color.Gray);
            if(!unlocked)
            {
                b.Draw(Game1.menuTexture,r,Game1.getSourceRectForStandardTileSheet(Game1.menuTexture,57),Color.White*.5f);
                return;
            }
            var item=pack?Game1.player.Items[slot]:slot<lots.Count?Preview(lots[slot]):null;
            if(item==null)return;
            bool ok=!pack||Ledger.Sellable(item);
            if(hot&&ok)b.Draw(Game1.staminaRect,r,Color.Wheat*.42f);
            item.drawInMenu(b,r.Location.ToVector2(),scale*(hot&&ok?1:.88f),ok?1:.32f,1,StackDrawType.Draw,Color.White,false);
            if(hot&&ok)
            {
                int price=pack?ModEntry.PortPrice((StardewValley.Object)item,Game1.player.UniqueMultiplayerID):lots[slot].Price;
                tip=$"{item.DisplayName}   x{item.Stack}\n{(pack?"Deposit":"Retrieve")}   {item.Stack*price:N0}g";
                if(pack)tip+="\nIncludes 25% Ship Bin bonus\nSells on return or when the last sailor leaves.";
            }
        }
        for(int i=0;i<Visible*Columns;i++)DrawCell(i,false);
        for(int i=0;i<36;i++)DrawCell(i,true);
        b.Draw(Game1.staminaRect,Track,Color.SaddleBrown*.58f);
        var thumb=Thumb;
        b.Draw(Game1.staminaRect,thumb,Game1.textColor);thumb.Inflate(-3,-3);
        b.Draw(Game1.staminaRect,thumb,Thumb.Contains(mouse)||grab>=0?Color.LightYellow:Color.Wheat);
        for(int j=-1;j<=1;j++)b.Draw(Game1.staminaRect,new Rectangle(thumb.X+3,thumb.Center.Y+j*6,thumb.Width-6,2),Color.Peru);
        Button(Cargo,"Crew cargo",54,140);Button(Done,"Done",740,84);
        Text(Game1.options.gamepadControls?"A   Stack     X   One     Y   Undo":"Click a stack or right-click for one",228,661,458);
        if(tip!=null)drawHoverText(b,tip,Game1.smallFont);
        drawMouse(b);
    }
}
