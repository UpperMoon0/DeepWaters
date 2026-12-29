using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed class RareGuide : IClickableMenu
{
    private readonly Texture2D art,icons;
    internal RareGuide(IModHelper helper)
    {
        art=helper.ModContent.Load<Texture2D>("assets/waters.png");
        icons=helper.ModContent.Load<Texture2D>("assets/rarities.png");
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)=>exitThisMenu();
    public override void receiveKeyPress(Keys key)=>exitThisMenu();
    public override void receiveGamePadButton(Buttons b)=>exitThisMenu();
    public override void draw(SpriteBatch b)
    {
        int w=Game1.uiViewport.Width,h=Game1.uiViewport.Height;
        float s=Math.Min(1.4f,Math.Min(w/1100f,h/810f));
        int x=(int)(w-1050*s)/2,y=(int)(h-766*s)/2;
        Rectangle Rect(int u,int v,int width,int height)=>new(x+(int)(u*s),y+(int)(v*s),(int)Math.Ceiling(width*s),(int)Math.Ceiling(height*s));
        void Text(string text,int u,int v,int max,Color color,float size=1)
        {
            var font=Game1.smallFont;
            float scale=s*Math.Min(size,max/font.MeasureString(text).X);
            b.DrawString(font,text,new Vector2(x+(int)(u*s),y+(int)(v*s)),color,0,Vector2.Zero,scale,SpriteEffects.None,1);
        }
        Color ink=new(16,30,55),gold=new(255,196,100),paper=new(255,241,200),mint=new(120,241,210);
        b.Draw(Game1.staminaRect,new Rectangle(0,0,w,h),Color.Black*.7f);
        b.Draw(Game1.staminaRect,Rect(-4,-4,1058,774),gold);
        b.Draw(Game1.staminaRect,Rect(0,0,1050,766),ink);
        Text("Rare fish of the valley",20,11,550,gold,1.3f);
        Text("Fishing 10     /     One catch each per day     /     Click to close",570,16,460,paper);
        b.Draw(art,Rect(0,54,1050,440),new Rectangle(0,(art.Height-art.Width*440/1050)/2,art.Width,art.Width*440/1050),Color.White);
        for(int i=0;i<3;i++)
        {
            var fish=Rarity.All[i];
            int col=i*350;
            if(i>0) b.Draw(Game1.staminaRect,Rect(col,494,2,272),gold*.45f);
            b.Draw(icons,Rect(col+14,507,58,58),new Rectangle(16*i,0,16,16),Color.White);
            Text(fish.Name,col+82,508,245,gold,1.2f);
            Text($"{fish.Price:N0}g   /   Difficulty {fish.Difficulty}",col+82,540,250,paper);
            Text(fish.Water,col+20,581,315,mint);
            Text(fish.Hours,col+20,608,315,paper);
            var hint=Game1.parseText(fish.Hint,Game1.smallFont,315);
            Text(hint,col+20,646,318,paper,Math.Min(1,74f/Game1.smallFont.MeasureString(hint).Y));
            string status=fish.Landed?"Landed today":fish.Map=="WitchSwamp"&&!Game1.MasterPlayer.mailReceived.Contains("henchmanGone")?
                "Help the henchman first":fish.Available?"Active now":"Outside feeding time";
            Text(status,col+20,730,310,mint);
        }
        drawMouse(b);
    }
}
