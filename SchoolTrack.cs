namespace DeepWaters;

// One per local voyage. Sample three seconds of actual fishing time, not
// a fixed number of frames, wall time or the final position alone.
internal sealed class SchoolTrack
{
    internal const int Radius=14;
    internal const int Outer=28;
    private const double SampleSeconds=.05;
    private readonly float[] samples=new float[60];
    private int cursor,count;
    private double elapsed,remainder,total;
    internal float Pull { get; private set; }
    internal float Center { get; private set; }
    internal float Error=>Pull-Center;
    internal double Accuracy=>count==0?1:Math.Clamp(total/count,0,1);
    // Share of bites drawn from the usual pool. The rest are local bycatch.
    internal const double MinimumShare=.26;
    internal double TargetShare=>MinimumShare+(1-MinimumShare)*Math.Pow(Accuracy,1.3);
    internal static int Limit(int strength)=>strength*36;

    internal void Reset()
    {
        cursor=count=0;
        total=elapsed=remainder=0;
        Pull=Center=0;
    }

    internal void Step(int strength,int direction,int steer,float dt)
    {
        if(strength<=0){Reset();return;}
        dt=Math.Clamp(dt,0,.05f);
        elapsed+=dt;
        // Mirror the school with the flow. Holding past the band overshoots it.
        Center=direction*8f*(float)Math.Sin(elapsed*1.2);
        float speed=direction*strength*9+steer*88;
        Pull=Math.Clamp(Pull+speed*dt,-Limit(strength),Limit(strength));
        remainder+=dt;
        if(remainder<SampleSeconds)return;
        remainder-=SampleSeconds;
        float score=Math.Clamp((Outer-Math.Abs(Error))/(Outer-Radius),0f,1f);
        if(count==samples.Length)total-=samples[cursor];
        else count++;
        samples[cursor]=score;
        total+=score;
        cursor=(cursor+1)%samples.Length;
    }
}
