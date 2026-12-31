using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed partial class Voyage
{
    internal void CheckCrewSonar()
    {
        if(!Has(3))throw new Exception("Shared sonar did not reach guest");
        var old=trackedLane;
        trackedLane=1;
        if(Scan(null).Band!=null)throw new Exception("Forecast without rod");
        if(MaxDepth<22&&Scan(new FishingRod(3)).Reason!="Needs 22 m of line")
            throw new Exception("Sonar ignored personal depth cap");
        trackedLane=old;
    }

    private void CheckSonar(FishingRod rod)
    {
        int saved=index,original=trackedLane,time=Game1.timeOfDay,wakes=track;
        float initial=depth;
        var master=Game1.MasterPlayer.modData;
        string sonar=Sea.Key+"part3";
        try
        {
            master[sonar]="0";
            Go(View.Cast);
            receiveKeyPress(Keys.E);
            receiveGamePadButton(Buttons.X);
            if(sonarControls||commands.Count!=2||depth!=initial||trackedLane!=original)
                throw new Exception("Uninstalled sonar exposed controls");
            master[sonar]="1";
            Go(View.Cast);
            int prior=Tracked;
            receiveGamePadButton(Buttons.RightShoulder);
            if(!sonarControls||Tracked==prior||depth!=initial)throw new Exception("Target change moved line");
            receiveKeyPress(Keys.Q);
            if(Tracked!=prior)throw new Exception("Target cycling");
            index=0;
            trackedLane=2;
            Game1.timeOfDay=1000;
            if(Scan(rod).Reason!="After 6 pm")throw new Exception("Missing time requirement");
            Game1.timeOfDay=2100;
            if(Scan(new FishingRod(1)).Reason!="Change training rod")throw new Exception("Training rod scan");
            if(Scan(null).Band!=null)throw new Exception("Missing rod");
            receiveGamePadButton(Buttons.X);
            if(Scan(rod).Band?.Best!=depth)throw new Exception("Snap to best");
            int checkedTargets=0;
            for(index=0;index<5;index++)
            for(int row=0;row<Pool.Length;row++)
            {
                trackedLane=FishingPools.Lane(row);
                var result=Scan(rod);
                if(!Pool[row].Active)
                {
                    if(result.Band!=null||result.Reason!=Pool[row].Rule)throw new Exception("Inactive fish");
                    continue;
                }
                var band=result.Band??throw new Exception("Missing reachable band");
                if(band.Low>band.Best||band.Best>band.High||band.High>MaxDepth)
                    throw new Exception("Invalid peak range");
                depth=band.Best;
                double peak=LiveChance(rod);
                for(int m=0;m<=MaxDepth;m++)
                {
                    depth=m;
                    double chance=LiveChance(rod);
                    if(chance>peak+1e-9||m>=band.Low&&m<=band.High&&chance<.95*peak-1e-9)
                        throw new Exception("Band failed exact hook comparison");
                }
                checkedTargets++;
            }
            index=4;
            track=3;
            trackedLane=3;
            depth=285;
            if(Giant)
            {
                var giant=Scan(rod);
                if(BaitCost>0&&Count(Bait)==0&&giant.Reason==null)throw new Exception("Missing giant bait");
                if(giant.Band!=null&&giant.Steady!=1)throw new Exception("Giant odds");
            }
            File.WriteAllText(Path.Combine(helper.DirectoryPath,"sonar.txt"),$"PASS {checkedTargets} targets at all depths, all 50 pool entries checked");
        }
        finally
        {
            index=saved;track=wakes;trackedLane=original;Game1.timeOfDay=time;master[sonar]="1";
            SelectDepth(initial);Go(View.Deck);
        }
    }

    internal void ClickSonar()
    {
        void Click(Rectangle rect)
        {
            var pt=R(rect.Center.X,rect.Center.Y,1,1).Location;
            receiveLeftClick(pt.X,pt.Y);
        }
        var top=echoes.First(x=>x.Bounds.X==702);
        Click(top.Bounds);
        if(Tracked!=top.Lane||draggingDepth||depth!=0)throw new Exception("Click target changed depth");
        Click(ShoalBounds());
        if(Tracked!=1||draggingDepth||depth!=0)throw new Exception("Click school");
        Click(commands.Single(c=>c.Label=="Set best").Rect);
        if(Scan(PreviewRod).Band?.Best!=depth)throw new Exception("Click best");
    }

    private string? oldUse;
    private int oldSchool;
    internal void NetPreview(bool show)
    {
        var data=Game1.MasterPlayer.modData;
        string key=Sea.Key+"shipNet/1";
        if(show)
        {
            oldSchool=sites[1].School;
            if(data.TryGetValue(key,out var used))oldUse=used;
            data.Remove(key);
            sites[1]=sites[1] with {School=0};
            OpenChart();PickRegion(1);Game1.setMousePosition(8,8);
        }
        else
        {
            if(oldUse!=null)data[key]=oldUse;
            sites[1]=sites[1] with {School=oldSchool};
            Go(View.Deck);
        }
    }

    internal void PreviewBasic(bool basic)
    {
        Game1.MasterPlayer.modData[Sea.Key+"part3"]=basic?"0":"1";
        if(basic)Go(View.Cast);else Go(View.Deck);
    }

    internal IEnumerable<(Rectangle,string)> SonarPanels(string? shot)
    {
        if(shot=="Fitting")
        {
            yield return(PartsPanel(),"parts");
            yield return(R(31,480,897,166),"refit");
            yield return(R(364,585,388,69),"install");
        }
        if(shot=="NetPreview")yield return(R(328,19,203,64),"trawl");
        if(shot=="Yard")
        {
            yield return(PartsPanel(),"check");
            yield return(R(480,78,450,196),"devices");
            yield return(R(28,279,676,196),"deepgear");
        }
        if(shot=="Target")yield return(R(31,91,895,505),"scan");
        if(shot=="Surface")yield return(R(689,87,242,290),"odds");
        if(shot=="Target")yield return(R(28,496,902,104),"compare");
        if(shot=="Basic")yield return(R(31,245,646,242),"bottom");
        if(shot=="Giant")yield return(R(31,222,646,265),"giant");
        if(shot=="Shelf")yield return(R(31,222,646,265),"shelf");
        int area=Array.IndexOf(new[]{"Coast","Ray","Tuna","Night","Deep"},shot);
        if(area>=0)yield return(R(689,87,242,290),"fish"+area);
    }
}
