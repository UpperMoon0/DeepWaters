using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewModdingAPI;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private static ModEntry? ocean;
    private Texture2D? surface,details;
    private SoundEffect? lapping;
    private SoundEffectInstance? loop;
    private bool muted;
    private void InstallOcean()
    {
        ocean=this;
        new Harmony(ModManifest.UniqueID).Patch(AccessTools.Method(typeof(Game1),nameof(Game1.DrawWorld)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(BeginSwell)),
            finalizer:new HarmonyMethod(typeof(ModEntry),nameof(EndSwell)));
        GameRunner.instance.Deactivated+=(_,_)=>{ if(loop!=null) loop.Volume=0; };
        new Harmony(ModManifest.UniqueID).Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.drawWater)),
            postfix:new HarmonyMethod(typeof(ModEntry),nameof(AfterWater)));
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>UpdateSeaSound();
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            StopSeaSound();
            lapping?.Dispose();
            lapping=null;
            windowLight?.Dispose();
            windowLight=null;
            muted=false;
        };
    }
    private void StopSeaSound()
    {
        loop?.Stop();
        loop?.Dispose();
        loop=null;
    }
    private void UpdateSeaSound()
    {
        if(muted || !Context.IsMainPlayer && Context.IsSplitScreen) return;
        if(!Context.IsWorldReady || Game1.currentLocation?.Name!=Boat)
        {
            if(loop!=null) StopSeaSound();
            return;
        }
        try
        {
            if(loop==null)
            {
                if(lapping==null)
                {
                    using var wav=File.OpenRead(Path.Combine(Helper.DirectoryPath,"assets","swell.wav"));
                    lapping=SoundEffect.FromStream(wav);
                }
                loop=lapping.CreateInstance();
                loop.LoopCount=255; // MonoGame infinite loop
                loop.Volume=0;
                loop.Play();
            }
            float volume=Game1.game1.IsActive?Game1.options.ambientVolumeLevel:0;
            float target=volume*(Game1.activeClickableMenu is BobberBar ? .26f : .52f);
            loop.Volume=Math.Clamp(loop.Volume+Math.Clamp(target-loop.Volume,-.035f,.012f),0,1);
        }
        catch(Exception ex)
        {
            muted=true;
            StopSeaSound();
            Monitor.Log("Offshore ambience unavailable: "+ex.Message,LogLevel.Warn);
        }
    }
    private static void AfterWater(GameLocation __instance,SpriteBatch __0)
    {
        if(__instance.Name==Boat) ocean?.DrawSea(__0);
    }
    internal static Rectangle SurfaceFrame()
    {
        int frame=(int)(Game1.currentGameTime.TotalGameTime.TotalSeconds*12%40);
        return new Rectangle(frame%5*576,frame/5*336,576,336);
    }
    private void DrawSea(SpriteBatch b)
    {
        surface??=Helper.ModContent.Load<Texture2D>("assets/surface.png");
        details??=Helper.ModContent.Load<Texture2D>("assets/swell.png");
        hull??=Helper.ModContent.Load<Texture2D>("assets/boat.png");
        var view=Game1.viewport;
        var offset=Game1.GlobalToLocal(view,Vector2.Zero)-new Vector2(0,Heave);
        var time=Game1.currentGameTime.TotalGameTime.TotalSeconds;
        var src=SurfaceFrame();
        var tint=Active.Value?.Region switch
        {
            1=>new Color(208,255,224),2=>new Color(195,211,248),
            3=>new Color(161,145,206),4=>new Color(134,107,165),_=>Color.White
        };
        tint=Color.Lerp(tint,new Color(tint.R*96/255,tint.G*126/255,tint.B*186/255),Dusk);
        for(int y=0;y<2;y++)
        for(int x=0;x<2;x++)
            b.Draw(surface,offset+new Vector2(x*2304,y*1344),src,tint,0,Vector2.Zero,4,SpriteEffects.None,0);

        // Slow, staggered schools pass underneath the highlights and the hull.
        for(int i=0;i<4;i++)
        {
            int dir=i%2==0?1:-1;
            int head=(int)((time*(13+i)+i*233+90)%920)-76;
            if(dir<0) head=768-head;
            for(int j=0;j<5;j++)
            {
                int x=head-dir*(j*10+j%2*7), y=190+65*i+(int)(16*Math.Sin(time*.49+j*.37+i)+j%3*6);
                float alpha=.23f+.09f*(float)Math.Sin(i+time*.74);
                b.Draw(details,offset+new Vector2(4*x,4*y),new Rectangle(0,52,16,7),Color.White*alpha,
                    .09f*(float)Math.Sin(3*time+j),Vector2.Zero,4,dir<0?SpriteEffects.FlipHorizontally:SpriteEffects.None,0);
            }
        }
        var bow=offset+new Vector2(17*64,13*64+Heave);
        b.Draw(details,bow+new Vector2(-8,464-Heave/2),new Rectangle(0,0,228,50),Color.White,0,Vector2.Zero,4,SpriteEffects.None,0);
        for(int i=0;i<330;i++)
        {
            double cycle=time*(.29+.03*(i%6))+i*.618;
            double life=cycle-Math.Floor(cycle);
            if(life>.42)continue;
            int seed=unchecked(i*99877+(int)cycle*3571);
            int x=(seed&1023)%768, y=((seed*137>>8)&1023)%576;
            if(x is >=270 and <=484 && y is >=336 and <=365)continue;
            int radius=(int)(Math.Sin(life*7.48)*3);
            if(radius<=0)continue;
            var point=offset+new Vector2((x+(int)(life*9))*4,y*4);
            var shine=tint*(radius==2?.64f:.33f);
            b.Draw(Game1.staminaRect,point-new Vector2(radius*4,0),null,shine,0,Vector2.Zero,new Vector2(4+8*radius,4),SpriteEffects.None,0);
            if(radius==2 && i%3==0)
                b.Draw(Game1.staminaRect,point-new Vector2(0,4),null,shine,0,Vector2.Zero,new Vector2(4,12),SpriteEffects.None,0);
        }
        // Buildings holds invisible collision tiles. Keep all artwork behind the rod and line.
        DrawVessel(b,bow,BoatTint);
    }
}
