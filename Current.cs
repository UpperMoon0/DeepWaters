using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private FishingRod? drifting;
    private Vector2 splash;
    private float pull;
    private static int Direction(Site site)=>site.Phase%2==0?1:-1;
    private static string Flow(Site site,int current)=>current==0?"Calm":
        (current==1?"Steady":current==2?"Rough":"Storm")+(Direction(site)>0?" east":" west");
    // The line rises as horizontal tension builds. The selected depth is never overwritten.
    private float WorkingDepth=>depth*(1-.12f*Math.Min(1,Math.Abs(pull)/112f));
    internal string? DriftHint=>drifting==null||Current==0?null:
        $"{Flow(Here,Current)}   {WorkingDepth:0.#} m   {(Direction(Here)>0?"Hold left":"Hold right")} to mend";

    internal void UpdateDrift()
    {
        if(Player.CurrentTool is not FishingRod rod||!rod.isFishing||rod.bobber.Value==Vector2.Zero||
            rod.isReeling||rod.pullingOutOfWater||rod.fishCaught)
        {
            drifting=null;pull=0;return;
        }
        if(rod.hit||rod.isNibbling||Game1.activeClickableMenu!=null||!Game1.shouldTimePass())return;
        bool west=helper.Input.IsDown(SButton.A)||helper.Input.IsDown(SButton.Left)||helper.Input.IsDown(SButton.DPadLeft);
        bool east=helper.Input.IsDown(SButton.D)||helper.Input.IsDown(SButton.Right)||helper.Input.IsDown(SButton.DPadRight);
        bool mend=Direction(Here)>0?west:east;
        MoveFloat(rod,Current,Direction(Here),mend,(float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds);
    }

    private void MoveFloat(FishingRod rod,int strength,int sign,bool mend,float dt)
    {
        var pos=rod.bobber.Value;
        if(drifting!=rod||Math.Abs(pos.X-splash.X-pull)>16||Math.Abs(pos.Y-splash.Y)>32)
        {
            drifting=rod;splash=pos;pull=0;
        }
        float limit=strength*36;
        float speed=mend?56:strength*9;
        float offset=Math.Clamp(Math.Abs(pull)+(mend?-1:1)*speed*Math.Clamp(dt,0,.05f),0,limit);
        if(strength==0||offset==Math.Abs(pull))return;
        float x=splash.X+sign*offset;
        var location=Player.currentLocation;
        // Stay in open water and leave clearance for the bobber sprite at deck edges.
        foreach(float dx in new[]{-10f,10f})
        {
            int tileX=(int)((x+dx)/64),tileY=(int)(pos.Y/64);
            if(tileX<0||tileY<0||tileX>=location.Map.Layers[0].LayerWidth||tileY>=location.Map.Layers[0].LayerHeight||
                !location.isTileFishable(tileX,tileY))return;
        }
        pull=sign*offset;
        rod.bobber.X=x;
    }
}
