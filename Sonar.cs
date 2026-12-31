using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed partial class Voyage
{
    // Targets are personal. The shared part only unlocks the controls.
    private int trackedLane=-1;
    private bool sonarControls;
    private readonly List<(Rectangle Bounds,int Lane)> echoes=new();
    private bool CanScan(int lane)=>lane>=0&&lane<Pool.Length+4&&
        (lane<3||lane>=7||(lane==3&&Giant)||(lane==5&&Spec=="Oceanographer"&&Here.Area<4)||(lane==6&&DeepShelf));
    private int Tracked=>CanScan(trackedLane)?trackedLane:FishingPools.Lane(Here.School);
    private string LaneName(int lane)
    {
        int id=Fish(lane);
        return id<18?Sea.Species[id].Name:ItemRegistry.GetDataOrErrorItem("(O)"+id).DisplayName;
    }
    private string? Missing(int lane,FishingRod? rod)
    {
        if(!Visible(lane))return lane==5?FishingPools.Areas[Here.Area+1][Here.Area==0?1:0].Rule:Pool[FishingPools.Row(lane)].Rule;
        if(LaneDepth(lane)>MaxDepth)return $"Needs {Math.Ceiling(LaneDepth(lane))} m of line";
        if(rod==null)return "Equip a fishing rod";
        if(!RodAllows(rod,Fish(lane)))return "Change training rod";
        if(lane==3&&!GiantReady(rod))return $"Bring a {Sea.Species[Bait].Name}";
        return null;
    }
    private void CycleTarget(int direction)
    {
        int lane=Tracked,n=Pool.Length+4;
        do lane=(lane+n+direction)%n;while(!CanScan(lane));
        trackedLane=lane;
    }
    private void SetBest()
    {
        if(!Has(3))return;
        var scan=Scan(PreviewRod);
        if(scan.Band is {} band)SelectDepth(band.Best);
    }

    private readonly record struct DepthBand(int Low,int Best,int High);
    private readonly record struct Forecast(DepthBand? Band,double Steady,double Drift,string? Reason);
    private sealed record Sweep(int Lane,int Limit,double Spread,bool GiantReady,LaneEntry[] Rows,DepthBand Band);
    private Sweep? lastSweep;
    private static double Probability(ReadOnlySpan<(int Lane,double Weight)> choices,int lane)
    {
        double total=0,weight=0;
        foreach(var entry in choices)
        {
            total+=entry.Weight;
            if(entry.Lane==lane)weight+=entry.Weight;
        }
        return total>0?weight/total:0;
    }

    private Forecast Scan(FishingRod? rod)
    {
        int lane=Tracked;
        if(Missing(lane,rod) is {} reason)return new(null,0,0,reason);
        var rows=Entries(rod);
        int limit=MaxDepth;
        double spread=DepthSpread;
        bool boss=GiantReady(rod);
        double Odds(float setting,int force=0)
        {
            if(boss&&InGiantBand(setting))return lane==3?1:0;
            Span<(int Lane,double Weight)> weights=stackalloc (int,double)[rows.Length];
            int n=RollWeights(rows,spread,LiftedDepth(setting,SchoolTrack.Limit(force)),
                force>0?SchoolTrack.MinimumShare:1,weights);
            return Probability(weights[..n],lane);
        }

        // Cache the whole-meter search. A different rod, bait, lure, time
        // window or upgrade changes the effective entries or depth curve.
        if(lastSweep is not {} cached||cached.Lane!=lane||cached.Limit!=limit||cached.Spread!=spread||
            cached.GiantReady!=boss||!rows.AsSpan().SequenceEqual(cached.Rows))
        {
            Span<double> chances=stackalloc double[limit+1];
            int best=0;
            for(int m=0;m<=limit;m++)
            {
                chances[m]=Odds(m);
                if(chances[m]>chances[best]||chances[m]==chances[best]&&
                    Math.Abs(m-LaneDepth(lane))<Math.Abs(best-LaneDepth(lane)))best=m;
            }
            int lo=best,hi=best;
            double threshold=chances[best]*.95;
            while(lo>0&&chances[lo-1]>=threshold)lo--;
            while(hi<limit&&chances[hi+1]>=threshold)hi++;
            lastSweep=new(lane,limit,spread,boss,rows,new(lo,best,hi));
        }
        return new(lastSweep.Band,Odds(depth),Odds(depth,Current),null);
    }

    private double LiveChance(FishingRod rod)
    {
        if(GiantReady(rod)&&InGiantBand(depth))return Tracked==3?1:0;
        return Probability(BiteMix(rod),Tracked);
    }
    private static string Percent(double chance)=>chance switch
    {
        >0 and <.001=>"~0.1%",
        <1 and >.9995=>"99.9%+",
        _=>$"{chance*100:0.#}%"
    };
}
