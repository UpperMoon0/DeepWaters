using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed partial class OffshoreFight
{
    internal void Stage(Hazard demo)
    {
        Begin(demo,360);
        remaining=1;
        elapsed=45;
        heat=Fuse*.65f;
        bar.bobberPosition=255;
        bar.bobberTargetPosition=255;
        bar.bobberSpeed=bar.bobberBarSpeed=0;
        bar.bobberBarPos=204;
        bar.distanceFromCatching=.55f;
    }

    internal static void Verify()
    {
        var bar=new BobberBar(Sea.Id(16),.5f,false,new(),null,true){scale=1,fadeIn=false,bobberBarHeight=200};
        var f=new OffshoreFight(bar,16);
        f.Stage(Hazard.Mine);
        f.Advance();
        float hot=f.heat;
        bar.bobberBarPos=0;
        f.Advance();
        if(f.heat>=hot)throw new Exception("Mine not cooling");
        f.Stage(Hazard.Jelly);
        bar.bobberInBar=true;
        f.Advance();
        if(bar.distanceFromCatching>=.55f)throw new Exception("Jelly");
        f.Stage(Hazard.Vortex);
        f.Advance();
        if(bar.bobberBarSpeed>=0)throw new Exception("Vortex");
        for(int i=12;i<=16;i++)
        {
            var b=new BobberBar(Sea.Id(i),.5f,false,new(),null,i>=15){scale=1,fadeIn=false,bobberPosition=180};
            var q=new OffshoreFight(b,i){remaining=0};
            int height=b.bobberBarHeight;
            b.bobberBarSpeed=4;
            for(int j=0;j<93;j++)q.Advance();
            if(i==12&&q.trail.Count!=43||i==13&&b.bobberSpeed<=0||i==14&&height<=b.bobberBarHeight||
                i==15&&b.bobberBarSpeed<=4||i==16&&b.bobberBarSpeed>=1)throw new Exception("Signature "+i);
            for(int j=0;j<117;j++)q.Advance();
            if(height!=b.bobberBarHeight)throw new Exception("Claw reset");
        }
        var chances=new int[3];
        for(int j=0;j<3;j++)
        {
            bar.difficulty=new[]{55,82,100}[j];
            for(int i=0;i<2000;i++)
            {
                int n=new OffshoreFight(bar,-1).count;
                if(n!=0&&n!=j+1)throw new Exception("Hazard count");
                if(n>0)chances[j]++;
            }
        }
        if(chances[0]<200||chances[0]>=chances[1]||chances[1]>=chances[2]||chances[2]>1400)throw new Exception("Hazard rate");
    }
}

internal sealed partial class Voyage
{
    internal void StageHazard(int i)=>fight!.Stage((OffshoreFight.Hazard)i);
}
