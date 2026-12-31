using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed partial class Voyage
{
    internal SchoolTrack TestTrack=>schoolTrack;
    internal Rectangle SailPanel()=>R(725,545,370,76);
    internal Rectangle DepthPanel()=>R(31,91,646,396);
    private Site? beforeShoal;
    internal void PreviewShoal(bool restore)
    {
        if(restore&&beforeShoal!=null)
        {
            sites[index]=beforeShoal;beforeShoal=null;
            return;
        }
        beforeShoal=Here;
        trackedLane=1;
        sites[index]=Here with {School=1,Current=2};
    }
    internal Rectangle PartsPanel()=>R(28,78,450,196);
    internal Rectangle SchoolPanel()=>R(730,FishListTop,329,FishRowPitch+FishRowHeight);

    private void CheckDailySchools()
    {
        int savedIndex=index;
        for(int area=0;area<sites.Length;area++)
        {
            index=area;
            var saved=sites[area];
            for(int row=0;row<Pool.Length;row++)
            {
                sites[area]=saved with { School=row };
                var bounds=ShoalBounds();
                if(bounds.Center.Y!=DepthY(Pool[row].Depth)||Fish(FishingPools.Lane(row))!=Pool[row].Id)
                    throw new Exception("Wrong depth or school species");
                foreach(float t in new[]{0f,2f,6f})
                for(int i=0;i<5;i++)
                {
                    var mark=ShoalMember(bounds,i,t);
                    if(!bounds.Contains(mark)||mark.Left<=115||mark.Right>=LineX-20||mark.Top<94||mark.Bottom>484)
                        throw new Exception($"School outside depth pane: {area}/{row}/{i}");
                }
                var reserved=new[]{bounds};
                for(int x=149;x<635;x+=30)
                {
                    int placed=SounderColumn(x,bounds.Center.Y,42,reserved);
                    if(new Rectangle(placed-25,bounds.Center.Y-21,50,42).Intersects(bounds))
                        throw new Exception("School obscured another fish");
                }
            }
            sites[area]=saved;
        }
        index=savedIndex;
        for(int area=0;area<sites.Length;area++)
        {
            var original=sites[area];
            sites[area]=original with {School=9};
            OpenChart();PickRegion(area);ScrollList(5);
            var lastFish=ChartPool.Last();
            if(!IsDailySchool(area,9)||IsDailySchool(area,0)||DailySchool(area)!=lastFish||
                !SchoolTip(lastFish,300).Contains(lastFish.Name)||!SchoolTip(lastFish,300).Contains("+22%"))
                throw new Exception("Daily school not identified on final page");
            sites[area]=original;
        }
        var crab=FishingPools.Areas[0][2];
        var rod=new FishingRod(3);
        int hour=Game1.timeOfDay;
        try
        {
            Game1.timeOfDay=1750;
            var coast=sites[0];
            sites[0]=coast with {School=2};
            PickRegion(0);StepFish(1);StepFish(1);StepFish(1);
            if(aim!=1||selected!=chart!.Regions.Length+2||commands[selected].Enabled)
                throw new Exception("Inactive school must be inspectable without changing aim");
            StepFish(1);
            if(aim<=2)throw new Exception("School trapped keyboard navigation");
            sites[0]=coast;
            if(SchoolStatus(crab,40,rod)!="Inactive now")throw new Exception("Early Bell Crab");
            Game1.timeOfDay=1800;
            if(SchoolStatus(crab,Sea.Limit(11,false),rod)!="Beyond your line"||
                SchoolStatus(crab,Sea.Limit(12,false),rod)!="Active now"||
                SchoolStatus(crab,40,null)!="Need a rod"||
                SchoolStatus(crab,40,new FishingRod(1))!="Change training rod")
                throw new Exception("Daily school ignored personal line or rod");
        }
        finally{Game1.timeOfDay=hour;}
        OpenChart();
    }

    private void CheckSchoolOdds()
    {
        var oldSite=Here;
        float oldDepth=depth;
        int oldTime=Game1.timeOfDay;
        bool rain=Game1.isRaining;
        var fittings=Game1.MasterPlayer.modData;
        string keel=Sea.Key+"part1",lights=Sea.Key+"part6";
        string priorKeel=fittings[keel],priorLights=fittings[lights];
        var rod=new FishingRod(3);
        var lure=(StardewValley.Object)ItemRegistry.Create("(O)SpecificBait");
        lure.preservedParentSheetIndex.Value=Sea.Id(14);
        double Chance()
        {
            var mix=BiteMix(rod);
            return mix.Single(c=>Fish(c.Lane)==14).Weight/mix.Sum(c=>c.Weight);
        }
        try
        {
            Game1.timeOfDay=2100;
            Game1.isRaining=true;
            fittings[keel]="0";
            fittings[lights]="0";
            sites[index]=Here with {Current=2,Phase=0};
            if(Current!=3||Has(6))throw new Exception("Expected rainy Abyss without upgrades");
            var log=new List<string>();
            foreach(bool bait in new[]{false,true})
            {
                rod.attachments[0]=bait?lure:null;
                double steady=0,drift=0,deeper=0;
                for(int row=0;row<Pool.Length;row++)
                {
                    sites[index]=Here with {School=row};
                    ResetDrift();
                    rod.bobber.Set(new Vector2(24,24)*64);
                    depth=267;
                    trackedLane=2;
                    var prediction=Scan(rod);
                    if(Math.Abs(prediction.Steady-Chance())>1e-9)throw new Exception("Steady forecast mismatch");
                    steady+=Chance();
                    for(int t=0;t<140;t++)MoveFloat(rod,Current,1,0,.05f);
                    if(Math.Abs(prediction.Drift-Chance())>1e-9||Math.Abs(LiveChance(rod)-Chance())>1e-9)
                        throw new Exception("Drift forecast mismatch");
                    drift+=Chance();
                    depth=300;
                    deeper+=Chance();
                    if(Math.Abs(Chance()/ (Mix(rod).Single(c=>Fish(c.Lane)==14).Weight/Mix(rod).Sum(c=>c.Weight))-.26)>1e-6)
                        throw new Exception("Bait/depth bypassed three-second aim");
                    if(BiteMix(new FishingRod(1)).Length!=0)
                        throw new Exception("Drift granted an ineligible catch");
                }
                log.Add($"Bait={bait}: steady={steady/10:P2} drifting={drift/10:P2} compensated={deeper/10:P2}");
                if(deeper>=steady*.30||drift>=steady*.30||bait&&steady<5)
                    throw new Exception(log.Last());
            }
            // Exercise the real GameLocation.getFish prefix too. No changes
            // to the live player's tool or random stream escape the fixture.
            int slot=Player.CurrentToolIndex;
            var prior=Player.Items[slot];
            var rng=Game1.random;
            try
            {
                Player.Items[slot]=rod;
                rod.isFishing=true;
                rod.isNibbling=true;
                Game1.random=new Random(13579);
                int lobster=0;
                for(int i=0;i<1000;i++)
                    if(Player.currentLocation.getFish(1000,null,3,Player,0,new Vector2(24,24)).ItemId==Sea.Id(14))lobster++;
                if(lobster<90||lobster>245)throw new Exception($"Offshore drift hook: {lobster}/1000");
                log.Add($"Native compensated casts with bait: {lobster}/1000");
            }
            finally
            {
                Player.Items[slot]=prior;
                Game1.random=rng;
                pending=-1;
                vanillaHook=null;
            }
            File.WriteAllLines(Path.Combine(helper.DirectoryPath,"drift.txt"),log);
            foreach(int dir in new[]{-1,1})
            foreach(int strength in new[]{1,2,3})
            foreach(int hz in new[]{20,30,60,120})
            {
                var loose=new SchoolTrack();
                var held=new SchoolTrack();
                for(int tick=0;tick<hz*8;tick++)
                {
                    loose.Step(strength,dir,0,1f/hz);
                    held.Step(strength,dir,held.Error*dir>6?-dir:0,1f/hz);
                }
                if(held.Accuracy<.99||loose.Accuracy>.001||held.TargetShare<=loose.TargetShare)
                    throw new Exception($"Steering {strength} at {hz} Hz");
            }
        }
        finally
        {
            fittings[keel]=priorKeel;
            fittings[lights]=priorLights;
            Game1.timeOfDay=oldTime;
            Game1.isRaining=rain;
            trackedLane=-1;
            sites[index]=oldSite;
            depth=oldDepth;
            ResetDrift();
        }
    }
}
