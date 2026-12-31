using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    internal void DrawCurrent(SpriteBatch b)
    {
        bool cast=drifting is {isFishing:true,isNibbling:false,hit:false} && Player.CurrentTool==drifting;
        if(!cast&&!Context.IsPlayerFree)return;
        int force=Current,dir=Direction(Here);
        bool track=cast&&force>0;
        float zoom=Math.Min(1f,(Game1.uiViewport.Width-32)/504f);
        Rectangle Rect(int x,int y,int w,int h)=>new(16+(int)(x*zoom),90+(int)(y*zoom),(int)Math.Ceiling(w*zoom),(int)Math.Ceiling(h*zoom));
        void Fill(int x,int y,int w,int h,Color c)=>b.Draw(Game1.staminaRect,Rect(x,y,w,h),c);
        void Label(string value,int x,int y,int width,Color ink)
        {
            float size=zoom*Math.Min(1,width/Game1.smallFont.MeasureString(value).X);
            b.DrawString(Game1.smallFont,value,Rect(x,y,1,1).Location.ToVector2(),ink,0,Vector2.Zero,size,SpriteEffects.None,1);
        }
        void Arrow(int x,int y,int sign,Color color)
        {
            Fill(x-11,y-3,23,6,color);
            for(int i=0;i<5;i++)Fill(x+sign*(10-2*i)-2,y-2-2*i,5,4+4*i,color);
        }
        bool forecast=cast&&Has(3);
        var panel=Rect(0,0,504,(track?141:72)+(forecast?34:0));
        drawTextureBox(b,panel.X,panel.Y,panel.Width,panel.Height,Color.White);
        chartSymbols??=helper.ModContent.Load<Texture2D>("assets/map-symbols.png");
        b.Draw(chartSymbols,Rect(21,17,36,36),new Rectangle(32,0,16,16),Color.White);
        if(track)
        {
            Label($"Now {WorkingDepth:0.#} m",61,22,133,Paper);
            Label($"Set {depth:0.#} m",204,22,109,Aqua);
        }
        else
        {
            Label(Sea.Areas[Here.Area],62,22,146,Paper);
            Label($"{depth:0.#} m",217,22,94,Aqua);
        }
        b.Draw(chartSymbols,Rect(320,17,36,36),new Rectangle(16,0,16,16),Color.White);
        Label(force switch{0=>"Calm",1=>"Steady",2=>"Strong",_=>"Storm"},363,22,81,Paper);
        if(force>0)Arrow(466,35,dir,Ink);
        if(forecast)
        {
            int y=track?121:52;
            Label(LaneName(Tracked),25,y,216,Paper);
            Label($"Bite now: {Percent(LiveChance(drifting!))}",254,y,222,Aqua);
        }
        if(!track)return;

        int center=150+(int)Math.Round(schoolTrack.Center);
        int marker=150+(int)Math.Round(schoolTrack.Pull);
        bool inside=Math.Abs(schoolTrack.Error)<=SchoolTrack.Radius;
        Fill(22,64,256,53,Gold);
        Fill(25,67,250,47,Ink);
        Fill(26,89,248,4,new Color(48,115,146));
        for(int j=-3;j<=3;j++)Fill(148+34*j,85,4,12,new Color(105,183,185));
        Fill(center-SchoolTrack.Outer,68,2*SchoolTrack.Outer,45,new Color(128,99,50));
        Fill(center-SchoolTrack.Radius,68,2*SchoolTrack.Radius,45,new Color(36,143,100));
        Fill(center-1,68,3,45,Color.PaleGreen);
        sounder??=helper.ModContent.Load<Texture2D>("assets/sounder.png");
        b.Draw(sounder,Rect(marker-15,69,31,44),new Rectangle(0,128,17,24),Color.White);
        if(inside)
            b.Draw(chartSymbols,Rect(298,73,36,36),new Rectangle(128,0,16,16),Color.White);
        else
            Arrow(316,90,schoolTrack.Error>0?-1:1,Aqua);
        Label(inside?"In school":schoolTrack.Error>0?"Tap left":"Tap right",341,64,141,inside?Aqua:Gold);
        // The arrow is instantaneous. This second readout reflects the recent
        // tracking score actually used at the bite, not a catch probability.
        Label($"Aim {schoolTrack.Accuracy:P0}",341,90,141,Paper);
    }
}
