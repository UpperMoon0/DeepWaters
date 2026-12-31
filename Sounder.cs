using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private const int SurfaceY=121, BottomY=455, WaterHeight=BottomY-SurfaceY, LineX=386;
    private Texture2D? sounder;
    private bool draggingDepth;
    private int DepthY(float meters)=>SurfaceY+(int)Math.Round(meters*WaterHeight/Floor);
    private void SetLine(int y)=>SelectDepth((y-SurfaceY)*Floor/(float)WaterHeight);

    // One real pool row, five sprites. Keep the cluster on the same
    // depth as the chart entry, clear of the lure, scale and line grips.
    private Rectangle ShoalBounds()=>new(139,DepthY(DailySchool(Here.Area).Depth)-31,144,62);
    private static Rectangle ShoalMember(Rectangle group,int n,float time)
    {
        int size=n==0?42:n<=2?30:24;
        int x=group.Center.X+(int)(7*MathF.Sin(time*.82f))+(n==0?0:n<=2?-40:40);
        int y=group.Center.Y+(n==0?0:n%2==0?15:-15);
        return new(x-size/2,y-size/2,size,size);
    }

    // Keep the original lane when there is room. A school mustn't hide a
    // neighbouring species at the same depth, or displace it vertically.
    private static int SounderColumn(int preferred,int y,int size,ReadOnlySpan<Rectangle> taken)
    {
        int best=preferred,score=int.MaxValue;
        ReadOnlySpan<int> slots=stackalloc int[]{preferred,150,198,246,294,340,435,483,531,579,627};
        foreach(int x in slots)
        {
            if(x-size/2<126||x+size/2>650||Math.Abs(x-LineX)<size/2+23)continue;
            var rect=new Rectangle(x-size/2-4,y-size/2-2,size+8,size+4);
            int penalty=Math.Abs(x-preferred);
            foreach(var other in taken)if(rect.Intersects(other))penalty+=other.Width>100?10000:1000;
            if(penalty<score){score=penalty;best=x;}
        }
        return best;
    }

    private void DrawSounder(SpriteBatch b)
    {
        sounder??=helper.ModContent.Load<Texture2D>("assets/sounder.png");
        var art=sounder;
        int y=DepthY(depth);
        void Fill(int x,int top,int w,int h,Color c)
        {
            if(h>0)b.Draw(Game1.staminaRect,R(x,top,w,h),c);
        }
        void Sprite(int x,int top,int sx,int w,int h,bool flip=false)=>
            b.Draw(art,R(x,top,w*2,h*2),new Rectangle(sx,128,w,h),Color.White,0,Vector2.Zero,
                flip?SpriteEffects.FlipHorizontally:SpriteEffects.None,1);
        // The bright middle marks the setting. The softer shoulders follow the bite curve.
        int span=(int)Math.Round(DepthSpread*WaterHeight/Floor);
        int t=Math.Max(94,y-span),u=Math.Min(484,y+span);
        int cut=(t-y+span)*64/span,end=128-(y+span-u)*64/span;
        b.Draw(art,R(98,t,576,u-t),new Rectangle(0,cut,288,end-cut),Color.White);
        if(MaxDepth<Floor)
        {
            int limit=DepthY(MaxDepth);
            Fill(98,limit+1,576,483-limit,Ink*.49f);
            for(int i=100;i<670;i+=16)Fill(i,limit,9,2,Color.SandyBrown*.9f);
        }
        // A recessed scale stays readable against the brightest water.
        Fill(34,94,64,390,new Color(20,46,69));
        Fill(34,94,3,390,new Color(40,83,99));
        Fill(94,94,2,390,new Color(5,32,53));
        Fill(96,94,2,390,new Color(91,167,171));
        Sprite(58,96,46,7,7);
        Sprite(58,467,46,7,7);
        for(int j=0;j<=20;j++)
        {
            int tick=SurfaceY+j*WaterHeight/20;
            bool major=j%5==0;
            int length=major?12:6;
            Fill(96-length,tick,length,major?3:2,major?Color.Wheat:Color.CadetBlue);
            if(!major)continue;
            string label=$"{j*Floor/20}m";
            float z=Math.Min(.86f,45/Game1.smallFont.MeasureString(label).X);
            b.DrawString(Game1.smallFont,label,R(38,tick-10,1,1).Location.ToVector2(),
                Color.Wheat,0,Vector2.Zero,scale*z,SpriteEffects.None,1);
        }
        for(int side=-1;side<=1;side+=2)
        {
            // Reflected highlights move away from the lure and fade into the water.
            for(int i=0;i<19;i++)
            {
                float f=(i+clock*1.75f)%19/19;
                int x=LineX+side*(26+(int)(f*239));
                int yy=y+(int)(Math.Sin(15*f+clock*2)*2);
                float opacity=.37f+.31f*MathF.Cos(f*15-clock*2);
                Fill(x-4,yy,9,2,new Color(255,245,173)*opacity);
                if(i%3==0)Fill(x,yy+5,4,2,Color.LightCyan*(opacity*.6f));
            }
        }
        Sprite(95,y-14,20,10,15);
        Sprite(654,y-14,20,10,15,true);
        Fill(LineX-2,94,4,y-115,Ink*.53f);
        Fill(LineX-1,94,2,y-115,Color.LightYellow);
        // Stopper and lure are centered on the same world depth as the indicator.
        if(y>=135)Sprite(LineX-7,94,46,7,7);
        Sprite(LineX-16,y-23,0,17,24);
        for(int i=0;i<5;i++)
        {
            float age=(clock*.48f+i*.2f)%1;
            int top=y-9-(int)(age*48);
            if(top<96)continue;
            int x=LineX+(i%2==0?-1:1)*(14+(int)(age*13+3*Math.Sin(clock*3+i)));
            int size=i%3==0?7:4;
            b.Draw(art,R(x,top,size,size),new Rectangle(34,128,7,7),Color.White*(1-age));
        }
    }
}
