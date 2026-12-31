using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private OffshoreFight? fight;
    private Texture2D? hazardSheet;

    internal void DrawFight(SpriteBatch b,BobberBar bar)
    {
        if(tuned!=bar||fight==null)return;
        hazardSheet??=helper.ModContent.Load<Texture2D>("assets/hazards.png");
        fight.Draw(b,hazardSheet);
    }
}

// Lives for a single local BobberBar. All positions use the green bar's 568px track.
internal sealed partial class OffshoreFight
{
    internal enum Hazard { Mine, Jelly, Vortex }
    private readonly BobberBar bar;
    private readonly int fish;
    private readonly float strength;
    private readonly int count;
    private int age,remaining,delay=44,elapsed,cut,burst;
    private float y,heat;
    private Hazard kind;
    private int cycle,origin,lastTick=-15;
    private float launch;
    private readonly Queue<float> trail=new();
    private ReelZone Zone=>ReelZone.At(bar.bobberBarPos,bar.bobberBarHeight);
    private bool Inside=>Zone.Covers(y);
    private int Fuse=>(int)MathHelper.Lerp(145,78,strength);
    private bool Active=>bar.scale>=1&&!bar.fadeIn&&!bar.fadeOut&&!bar.handledFishResult;

    internal OffshoreFight(BobberBar bar,int fish)
    {
        this.bar=bar;
        this.fish=fish;
        strength=Math.Clamp((bar.difficulty-45)/55f,0,1);
        if(bar.difficulty>=45 && Game1.random.NextDouble()<.12+.48*strength)
            count=HazardLimit(bar.difficulty);
        remaining=count;
    }

    private static int HazardLimit(float difficulty)=>difficulty>=95?3:difficulty>=78?2:difficulty>=45?1:0;

    internal void Advance()
    {
        if(burst>0){burst--;return;}
        if(!Active)return;
        age++;
        if(fish>=12)Signature();
        if(remaining<=0)return;
        if(delay>0)
        {
            if(--delay>0)return;
            var next=(Hazard)Game1.random.Next(3);
            if(remaining<count&&next==kind)next=(Hazard)(((int)kind+1)%3);
            // Keep mines escapable even with stacked cork bobbers. Edge lanes
            // always leave the other end free. Avoid existing treasure.
            float spot=bar.bobberBarPos+bar.bobberBarHeight/2f<284
                ?Game1.random.Next(390,507):Game1.random.Next(62,179);
            if(bar.treasure&&!bar.treasureCaught&&Math.Abs(spot-bar.treasurePosition-24)<50)
                spot=spot<284?spot+80:spot-80;
            Begin(next,spot);
            ModEntry.Learn("hazards");
        }
        elapsed++;
        if(elapsed<=30)return;
        if(kind==Hazard.Mine)
        {
            float last=heat;
            heat=Math.Clamp(heat+(Inside?1:-2),0,Fuse);
            if(Inside&&age-lastTick>=8&&(last==0||(int)(last*8/Fuse)!=(int)(heat*8/Fuse)))
            {
                Game1.playSound("smallSelect");
                lastTick=age;
            }
            if(heat>=Fuse)
            {
                burst=24;
                Game1.playSound("explosion");
                // Native escape, including rod cleanup and the normal bait/tackle cost.
                bar.emergencyShutDown();
                return;
            }
        }
        else if(Inside)
        {
            if(kind==Hazard.Jelly&&bar.bobberInBar)
                bar.distanceFromCatching=Math.Max(.001f,bar.distanceFromCatching-.002f*Zone.Rate(bar.bobberPosition+24)*(.5f+.5f*strength));
            if(kind==Hazard.Vortex)
                bar.bobberBarSpeed+= (y<284?1:-1)*(.14f+.22f*strength);
        }
        if(elapsed>=180)
        {
            remaining--;
            delay=42;
            heat=0;
        }
    }

    private void Begin(Hazard hazard,float position)
    {
        kind=hazard;
        y=position;
        heat=elapsed=delay=0;
    }

    // Each signature has an advance cue to the left of the track.
    private void Signature()
    {
        cycle=age%210;
        if(cycle==68)
        {
            origin=bar.bobberPosition<266?1:-1;
            launch=bar.bobberPosition;
        }
        if(fish==12)
        {
            trail.Enqueue(bar.bobberPosition);
            if(trail.Count>43)trail.Dequeue();
        }
        if(cycle<68||cycle>169)return;
        int frame=cycle-68;
        switch(fish)
        {
            case 13: // Spiral away then return toward the shell's starting depth.
                float target=launch+origin*205*MathF.Sin(frame*MathF.PI/101);
                bar.bobberTargetPosition=bar.bobberPosition;
                bar.bobberSpeed=Math.Clamp((target-bar.bobberPosition)*.85f,-10,10);
                break;
            case 14: // Two claw pinches close from both ends.
                int full=bar.bobberBarHeight+cut;
                int shrink=(int)(full*.32f*MathF.Sin(MathF.PI*(frame%51)/50));
                bar.bobberBarHeight=full-shrink;
                bar.bobberBarPos=Math.Clamp(bar.bobberBarPos+(shrink-cut)*.5f,0,568-bar.bobberBarHeight);
                cut=shrink;
                break;
            case 15: // A rolling swell changes direction halfway through.
                bar.bobberBarSpeed+=origin*.32f*MathF.Sin(frame*MathF.Tau/101);
                break;
            case 16: // Ice slows corrections in both directions.
                bar.bobberBarSpeed*=.91f;
                break;
        }
    }

    internal void Draw(SpriteBatch b,Texture2D sheet)
    {
        if(!Active&&burst==0)return;
        Game1.StartWorldDrawInUI(b);
        try
        {
            Vector2 root=new Vector2(bar.xPositionOnScreen+82,bar.yPositionOnScreen+12)+bar.everythingShake;
            void Icon(int n,float x,float h,float scale,float alpha=1)=>
                b.Draw(sheet,root+new Vector2(x,h),new Rectangle(n*16,0,16,16),Color.White*alpha,0,new Vector2(8),scale,SpriteEffects.None,.95f);
            void Line(int x,int h,int w,int height,Color c)=>
                b.Draw(Game1.staminaRect,new Rectangle((int)root.X+x,(int)root.Y+h,w,height),c);
            if(burst>0){Icon(3,0,y,2+(24-burst)*.16f,Math.Min(1,burst/10f));return;}
            // Preserve the native fish and treasure sprites. Translucent
            // wings plus high-contrast side ticks distinguish both boundaries.
            var zone=Zone;
            int top=(int)bar.bobberBarPos, bottom=top+bar.bobberBarHeight;
            int low=(int)zone.Top, high=low+zone.Height;
            var pale=new Color(196,237,231)*.53f;
            if(low>top)Line(-18,top,36,low-top,pale);
            if(high<bottom)Line(-18,high,36,bottom-high,pale);
            for(int side=-1;side<=1;side+=2)
            {
                int x=side<0?-21:17;
                Line(x,low,4,zone.Height,new Color(23,85,60));
                Line(x+1,low+1,2,zone.Height-2,new Color(226,255,132));
                int tick=side<0?-21:10;
                Line(tick,low,11,3,Color.White);
                Line(tick,high-3,11,3,Color.White);
            }
            if(fish>=12&&cycle>=36&&cycle<169)
            {
                Icon(fish-8,-84,bar.bobberPosition+24,2,cycle<68?.6f:1);
                if(fish==12&&cycle>=68)
                {
                    int i=0;
                    foreach(float old in trail)
                    {
                        if(i++%21!=0||Math.Abs(old-bar.bobberPosition)<35)continue;
                        b.Draw(Game1.mouseCursors,root+new Vector2(0,old+24),new Rectangle(614,1840,20,20),
                            Color.White*.49f,0,new Vector2(10),2,SpriteEffects.None,.88f);
                    }
                }
            }
            if(remaining<=0||delay>0)return;
            bool warning=elapsed<=30;
            bool overlap=Math.Abs(bar.bobberPosition+24-y)<34 ||
                (bar.treasure&&!bar.treasureCaught&&Math.Abs(bar.treasurePosition+24-y)<34);
            var tint=warning?Color.Wheat:kind==Hazard.Mine?Color.OrangeRed:kind==Hazard.Jelly?Color.Violet:Color.Cyan;
            // One sprite, with a fixed pointer on the track when the native fish
            // or treasure occupies its row. Don't obscure either target.
            int rowY=(int)y;
            for(int j=0;j<5;j++)
            {
                Line(-33+2*j,rowY-9+j*2,2,18-j*4,Game1.textColor);
                if(j<4)Line(-33+2*j,rowY-7+j*2,2,14-j*4,tint);
            }
            if(!overlap)Line(-18,rowY-2,36,4,tint*.72f);
            Icon((int)kind,overlap?-45:0,y,2,warning?.55f:1);
            if(kind==Hazard.Vortex&&!warning&&Inside)
            {
                int dir=y<284?1:-1;
                for(int j=0;j<4;j++)Line(-7+j*2,rowY+dir*(18+2*j),14-j*4,2,Color.Cyan);
            }
            if(kind==Hazard.Mine)
            {
                int row=(int)y+17;
                Line(-57,row,44,10,new Color(58,27,43));
                Line(-55,row+2,40,6,new Color(98,66,65));
                Line(-55,row+2,(int)(40*heat/Fuse),6,heat>Fuse*.7f?Color.OrangeRed:Color.Gold);
            }
        }
        finally{Game1.EndWorldDrawInUI(b);}
    }
}
