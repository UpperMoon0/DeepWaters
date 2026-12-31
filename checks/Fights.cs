using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal sealed partial class OffshoreFight
{
    internal void Stage(Hazard demo)
    {
        Begin(demo,327);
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
        foreach(var (raw,expectedHeight) in new[]{(96,96),(176,176),(188,182),(224,200),(256,216),(320,248)})
        {
            int height=ReelZone.OffshoreHeight(raw);
            if(height!=expectedHeight)throw new Exception("Diminishing returns "+raw);
            for(int y=0;y<=568-height;y++)
            {
                var core=ReelZone.At(y,height);
                if(core.Top<y||core.Bottom>y+height||core.Height!=96||core.Covers(core.Top-1)||!core.Covers(core.Top)||core.Covers(core.Bottom))throw new Exception("Core bounds");
                if(y==0&&!core.Covers(24)||y==568-height&&!core.Covers(556))throw new Exception("End fish unreachable");
            }
        }
        int[] expected={65,71,76,75,80,85,85,89,92,90,94,98,96,101,105,110,120};
        for(int i=0;i<expected.Length;i++)
        {
            var native=new BobberBar(Sea.Id(i),.5f,false,new(),null,i>=15);
            if(native.difficulty!=expected[i])throw new Exception($"Offshore difficulty {i}: {native.difficulty}");
            var fight=new OffshoreFight(native,i);
            if(fight.strength is <0 or >1||fight.Fuse<78||fight.Fuse>145||fight.count>HazardLimit(native.difficulty))
                throw new Exception($"Offshore hazard scaling {i}");
        }
        foreach(var (difficulty,limit) in new[]{(44,0),(45,1),(77,1),(78,2),(94,2),(95,3),(100,3),(120,3)})
            if(HazardLimit(difficulty)!=limit)throw new Exception($"Hazard threshold {difficulty}");
        var bar=new BobberBar(Sea.Id(16),.5f,false,new(),null,true){scale=1,fadeIn=false,bobberBarHeight=200};
        var f=new OffshoreFight(bar,16);
        f.Stage(Hazard.Mine);
        f.Advance();
        float hot=f.heat;
        bar.bobberBarPos=300;
        if(f.y<bar.bobberBarPos||f.Inside)throw new Exception("Mine must be in the pale edge");
        f.Advance();
        if(f.heat>=hot)throw new Exception("Mine not cooling");
        foreach(var hazard in new[]{Hazard.Jelly,Hazard.Vortex})
        {
            f.Stage(hazard);bar.bobberBarPos=300;bar.bobberInBar=true;
            f.Advance();
            if(bar.distanceFromCatching!=.55f||bar.bobberBarSpeed!=0)throw new Exception("Wing triggered "+hazard);
        }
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
            for(int j=0;j<93;j++)
            {
                q.Advance();
                if(q.Zone.Height!=96||q.Zone.Top<b.bobberBarPos||q.Zone.Bottom>b.bobberBarPos+b.bobberBarHeight)
                    throw new Exception("Pinch moved core outside bar");
            }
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
    // Drive the real patched Stardew update, not a separate model of it.
    internal void CheckReelRate(BobberBar bar)
    {
        void Frame(BobberBar sample,float center,float expected)
        {
            sample.scale=1;sample.fadeIn=sample.fadeOut=false;
            sample.bobberPosition=sample.bobberTargetPosition=center-24;
            sample.bobberSpeed=sample.bobberBarSpeed=0;
            sample.bobberBarPos=184;sample.bobberBarHeight=200;
            sample.distanceFromCatching=.5f;
            sample.update(Game1.currentGameTime);
            float change=sample.distanceFromCatching-.5f;
            if(!sample.bobberInBar||Math.Abs(change-expected)>.00001f)
                throw new Exception($"Reel at {center}, got {change} instead of {expected}");
        }
        Frame(bar,284,.002f);
        Frame(bar,212,.0007f);
        Frame(bar,350,.0007f);
        Frame(new BobberBar("128",.5f,false,new(),null,false),212,.002f);
    }

    internal void StageHazard(int i)=>fight!.Stage((OffshoreFight.Hazard)i);
}
