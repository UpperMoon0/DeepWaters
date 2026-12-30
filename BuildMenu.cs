using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private sealed class BuildMenu : IClickableMenu
    {
        private readonly ModEntry mod;
        private readonly int stage=Stage;
        private int[] remaining,offer;
        private bool pending=Pending;
        private bool Current=>!Built&&Stage==stage&&ConstructionUnlocked;
        private void Refresh()
        {
            pending=Pending||!Current;
            remaining=Plan.Parts.Select(Remaining).ToArray();
            offer=Plan.Parts.Select((part,i)=>Math.Min(remaining[i],Held(part))).ToArray();
        }
        private bool donate;
        private Texture2D? sea;
        private float scale;
        private int left,top;
        private Step Plan=>Steps[stage];
        private bool CanGive=>Current&&!pending&&!TransferPending&&offer.Any(n=>n>0);
        private Rectangle R(int x,int y,int w,int h)=>new(left+(int)(x*scale),top+(int)(y*scale),(int)(w*scale),(int)(h*scale));
        private Rectangle GiveButton=>R(516,374,224,62);
        private Rectangle Cancel=>R(34,374,158,62);
        private void Layout()
        {
            scale=Math.Min(1.2f,Math.Min(Game1.uiViewport.Width/794f,Game1.uiViewport.Height/490f));
            left=(Game1.uiViewport.Width-(int)(774*scale))/2;
            top=(Game1.uiViewport.Height-(int)(470*scale))/2;
        }
        internal BuildMenu(ModEntry owner)
        {
            mod=owner;
            remaining=Plan.Parts.Select(Remaining).ToArray();
            offer=Plan.Parts.Select((part,i)=>Math.Min(remaining[i],Held(part))).ToArray();
            Layout();
        }
        private void Deliver()
        {
            if(!Current||Pending||!IsPier()||!Near(Gangway)||!ClearBerth(Game1.currentLocation))
            {
                exitThisMenu();
                Game1.showRedMessage("The shipyard changed. Check the sign again.");
                return;
            }
            if(!CanGive)return;
            if(Plan.Parts.Where((p,i)=>remaining[i]!=Remaining(p)||offer[i]>Held(p)).Any())
            {
                Refresh();
                Game1.showRedMessage("Supplies changed. Review the updated offer.");
                return;
            }
            exitThisMenu();
            Send("donate",stage,"v2:"+string.Join(",",offer));
        }
        public override void receiveLeftClick(int x,int y,bool playSound=true)
        {
            if(Cancel.Contains(x,y))exitThisMenu();
            else if(GiveButton.Contains(x,y))Deliver();
        }
        public override void receiveKeyPress(Keys key)
        {
            if(key==Keys.Escape)exitThisMenu();
            else if(key==Keys.Right)donate=CanGive;
            else if(key==Keys.Tab)donate=CanGive&&!donate;
            else if(key==Keys.Left)donate=false;
            else if(key==Keys.Enter){if(donate)Deliver();else exitThisMenu();}
        }
        public override void receiveGamePadButton(Buttons button)
        {
            if(button==Buttons.A)receiveKeyPress(Keys.Enter);
            if(button==Buttons.B)exitThisMenu();
            if(button==Buttons.DPadLeft)donate=false;
            if(button==Buttons.DPadRight)donate=CanGive;
        }
        public override void draw(SpriteBatch b)
        {
            Layout();
            // Keep open menus in sync with other farmers while preserving the
            // click-time check if state changes between frames.
            if(Current)Refresh();
            else pending=true;
            void Panel(Rectangle r,Color tint)=>drawTextureBox(b,r.X,r.Y,r.Width,r.Height,tint);
            void Text(string text,int x,int y,int w,float size=1,Color? color=null)
            {
                if(text.Length==0)return;
                float z=scale*Math.Min(size,w/Game1.smallFont.MeasureString(text).X);
                b.DrawString(Game1.smallFont,text,R(x,y,0,0).Location.ToVector2(),color??Game1.textColor,0,Vector2.Zero,z,SpriteEffects.None,1);
            }
            void Bar(int x,int y,int w,int h,Color color)=>b.Draw(Game1.staminaRect,R(x,y,w,h),color);
            b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.55f);
            Panel(R(0,0,774,470),Color.White);
            Text(Plan.Name,38,28,362,1.35f);
            Text($"Tidefin    {stage+1} / 4",526,34,202);
            for(int i=0;i<4;i++)Bar(38+i*176,76,168,8,i<=stage?Color.DarkGreen:Color.Peru);
            sea??=mod.Helper.ModContent.Load<Texture2D>("assets/sea.png");
            b.Draw(sea,R(36,111,350,222),new Rectangle(0,0,220,120),Color.White);
            if(stage<3)
            {
                mod.construction??=mod.Helper.ModContent.Load<Texture2D>("assets/construction.png");
                b.Draw(mod.construction,R(44,106,334,215),new Rectangle(0,(stage+1)*144,224,144),Color.White);
            }
            else DrawVessel(b,mod.hull??=mod.Helper.ModContent.Load<Texture2D>("assets/boat.png"),mod.Flag,R(44,113,334,215),Color.White);
            for(int i=0;i<Plan.Parts.Length;i++)
            {
                var p=Plan.Parts[i];int y=104+i*82+(3-Plan.Parts.Length)*41;
                Bar(406,y,334,75,new Color(255,231,177));
                if(p.Id=="g")Text("g",432,y+8,44,1.7f,Color.DarkGoldenrod);
                else
                {
                    var item=ItemRegistry.GetDataOrErrorItem(p.Id);
                    b.Draw(item.GetTexture(),R(414,y+7,58,58),item.GetSourceRect(),Color.White);
                }
                Text(p.Id=="g"?"Gold":p.Label,484,y+7,152);
                Text(remaining[i]==0?"Done":offer[i]==0?"":$"+{offer[i]:N0}",644,y+7,90,1,Color.DarkGreen);
                int paid=p.Count-remaining[i];
                Text($"{paid:N0} / {p.Count:N0}",484,y+34,226,.82f);
                Bar(484,y+58,236,8,Color.Peru);
                Bar(484,y+58,236*(paid+offer[i])/p.Count,8,Color.SeaGreen);
                Bar(484,y+58,236*paid/p.Count,8,Color.DarkGreen);
            }
            var mouse=new Point(Game1.getMouseX(),Game1.getMouseY());
            Panel(Cancel,!donate&&!GiveButton.Contains(mouse)||Cancel.Contains(mouse)?Color.White:Color.Wheat);
            Text("Close",79,391,98);
            if(CanGive)
            {
                Panel(GiveButton,donate||GiveButton.Contains(mouse)?Color.White:Color.Wheat);
                Text(Plan.Parts[0].Id=="g"?$"Pay {offer[0]:N0}g":"Donate supplies",545,391,175);
            }
            Text(!Current?"Stage changed. Reopen the sign.":pending?"Ready tomorrow":CanGive?"Due next morning when full":"Bring supplies to the pier",209,393,291,.87f);
            drawMouse(b);
        }
    }
}
