using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private FishingRod? drifting;
    private Vector2 splash;
    // Sprite travel is collision-limited. Line tension and encounter odds aren't.
    private float spritePull;
    private readonly SchoolTrack schoolTrack=new();
    private bool learnedCurrent;
    private static int Direction(Site site)=>site.Phase%2==0?1:-1;
    private static string Flow(Site site,int current)=>current==0?"Calm":
        (current==1?"Steady":current==2?"Strong":"Storm")+(Direction(site)>0?" right":" left");
    // The line rises as horizontal tension builds. The selected depth is never overwritten.
    private static float LiftedDepth(float setting,float pull)=>setting*(1-.12f*Math.Min(1,Math.Abs(pull)/112f));
    private float WorkingDepth=>LiftedDepth(depth,schoolTrack.Pull);
    internal void ResetDrift()
    {
        drifting=null;
        spritePull=0;
        schoolTrack.Reset();
    }

    internal void UpdateDrift()
    {
        if(Player.CurrentTool is not FishingRod rod||!rod.isFishing||rod.bobber.Value==Vector2.Zero||
            rod.isReeling||rod.pullingOutOfWater||rod.fishCaught)
        {
            ResetDrift();
            return;
        }
        if(rod.hit||rod.isNibbling||Game1.activeClickableMenu!=null||!Game1.shouldTimePass())return;
        bool west=helper.Input.IsDown(SButton.A)||helper.Input.IsDown(SButton.Left)||helper.Input.IsDown(SButton.DPadLeft);
        bool east=helper.Input.IsDown(SButton.D)||helper.Input.IsDown(SButton.Right)||helper.Input.IsDown(SButton.DPadRight);
        MoveFloat(rod,Current,Direction(Here),(east?1:0)-(west?1:0),(float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds);
    }

    private void MoveFloat(FishingRod rod,int strength,int sign,int steer,float dt)
    {
        var pos=rod.bobber.Value;
        if(drifting!=rod||Math.Abs(pos.X-splash.X-spritePull)>16||Math.Abs(pos.Y-splash.Y)>32)
        {
            ResetDrift();
            drifting=rod;
            splash=pos;
        }
        if(strength>0&&!learnedCurrent){ModEntry.LearnCurrent();learnedCurrent=true;}
        schoolTrack.Step(strength,sign,steer,dt);
        if(spritePull==schoolTrack.Pull)return;
        // Limit the step too: after a long collision the next free tile
        // might be on the far side of a narrow obstacle.
        float next=Math.Clamp(schoolTrack.Pull,spritePull-6,spritePull+6);
        float x=splash.X+next;
        var location=Player.currentLocation;
        // Keep the sprite in water. The line still feels the current beside the hull.
        for(int side=-1;side<=1;side+=2)
        {
            int tileX=(int)Math.Floor((x+side*10f)/64),tileY=(int)Math.Floor(pos.Y/64);
            if(tileX<0||tileY<0||tileX>=location.Map.Layers[0].LayerWidth||tileY>=location.Map.Layers[0].LayerHeight||
                !location.isTileFishable(tileX,tileY))return;
        }
        spritePull=next;
        rod.bobber.X=x;
    }
}
