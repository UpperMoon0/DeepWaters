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
    private Texture2D? surface,details,spray;
    private SoundEffect? lapping,breaker;
    private SoundEffectInstance? hit;
    private long lastWave=-1;
    private SoundEffectInstance? loop;
    private bool muted;
    private void InstallOcean()
    {
        ocean=this;
        InstallPortMusic();
        new Harmony(ModManifest.UniqueID).Patch(AccessTools.Method(typeof(Game1),nameof(Game1.DrawWorld)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(BeginSwell)),
            finalizer:new HarmonyMethod(typeof(ModEntry),nameof(EndSwell)));
        new Harmony(ModManifest.UniqueID).Patch(AccessTools.Method(typeof(Farmer),nameof(Farmer.draw),new[]{typeof(SpriteBatch)}),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(BeginCrewDraw)),
            finalizer:new HarmonyMethod(typeof(ModEntry),nameof(EndCrewDraw)));
        GameRunner.instance.Deactivated+=(_,_)=>{ if(loop!=null) loop.Volume=0; if(hit!=null)hit.Volume=0; };
        new Harmony(ModManifest.UniqueID).Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.drawWater)),
            postfix:new HarmonyMethod(typeof(ModEntry),nameof(AfterWater)));
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>UpdateSeaSound();
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            StopSeaSound();
            lapping?.Dispose();
            lapping=null;
            breaker?.Dispose();
            breaker=null;
            windowLight?.Dispose();
            windowLight=null;
            muted=false;
            dockBackdropWarning=false;
        };
    }
    private void StopSeaSound()
    {
        loop?.Stop();
        loop?.Dispose();
        loop=null;
        hit?.Stop();
        hit?.Dispose();
        hit=null;
        lastWave=-1;
    }
    private void UpdateSeaSound()
    {
        if(muted || Context.ScreenId!=0)return;
        if(!Context.IsWorldReady || Docked || (Game1.currentLocation?.Name!=Boat && !(Context.IsSplitScreen && Game1.getOnlineFarmers().Any(f=>f.IsLocalPlayer && f.currentLocation?.Name==Boat))))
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
            // Lead the bow lift by the recording's short wooden knock.
            long wave=(long)(Cycle+.11);
            if(lastWave>=0 && wave>lastWave)
            {
                if(breaker==null)
                {
                    using var stream=File.OpenRead(Path.Combine(Helper.DirectoryPath,"assets","breaker.wav"));
                    breaker=SoundEffect.FromStream(stream);
                }
                hit??=breaker.CreateInstance();
                if(hit.State!=SoundState.Stopped)hit.Stop();
                hit.Pitch=.065f*(float)Math.Sin(wave*2.4);
                hit.Volume=target*.65f;
                hit.Play();
            }
            lastWave=wave;
            if(hit!=null)hit.Volume=target*(.62f+.12f*(float)Math.Sin(wave*1.73));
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
        if(!Context.IsWorldReady||__instance!=Game1.currentLocation)return;
        if(__instance.Name==Boat)ocean?.DrawSea(__0);
        else if(__instance.Name=="Beach")ocean?.DrawMooring(__0);
    }
    internal static Rectangle SurfaceFrame()
    {
        int frame=(int)(Game1.currentGameTime.TotalGameTime.TotalSeconds*12%40);
        return new Rectangle(frame%5*576,frame/5*336,576,336);
    }
    private bool dockBackdropWarning;
    private void DrawDockBackdrop(SpriteBatch b,Vector2 offset)
    {
        var beach=Game1.getLocationFromName("Beach");
        if(beach?.Map==null)return;
        // Translate the camera, not the Beach map. Use the game's actual
        // seasonal layers, animated water, coastline masks and water color.
        var portView=Game1.viewport;
        portView.X+=(Berth.X-17)*64;
        portView.Y+=(Berth.Y-13)*64;
        void Layer(xTile.Layers.Layer layer)=>layer.Draw(Game1.mapDisplayDevice,portView,
            xTile.Dimensions.Location.Origin,false,4,-1f);
        var camera=Game1.viewport;
        var phase=(beach.waterAnimationIndex,beach.waterPosition,beach.waterTileFlip);
        try
        {
            foreach(var layer in beach.backgroundLayers)Layer(layer.Key);
            // The Beach may be idle while everyone is aboard. Borrow the
            // deck's vanilla water clock for this draw only, never a net field.
            if(!beach.farmers.Any(f=>f.IsLocalPlayer))
            {
                var deck=Game1.currentLocation;
                beach.waterAnimationIndex=deck.waterAnimationIndex;
                beach.waterPosition=deck.waterPosition;
                beach.waterTileFlip=deck.waterTileFlip;
            }
            Game1.viewport=portView;
            beach.drawWater(b);
            Game1.viewport=camera;
            foreach(var layer in beach.buildingLayers)Layer(layer.Key);
            foreach(var layer in beach.frontLayers)Layer(layer.Key);
            foreach(var layer in beach.alwaysFrontLayers)Layer(layer.Key);
        }
        catch(Exception ex)
        {
            if(!dockBackdropWarning){Monitor.Log("Dock backdrop unavailable: "+ex.Message,LogLevel.Warn);dockBackdropWarning=true;}
            var deck=Helper.ModContent.Load<Texture2D>("assets/deck.png");
            for(int x=0;x<17;x++)
                b.Draw(deck,new Rectangle((int)offset.X+x*64,(int)offset.Y+18*64,64,64),new Rectangle(96,64,16,16),Color.White);
        }
        finally
        {
            Game1.viewport=camera;
            (beach.waterAnimationIndex,beach.waterPosition,beach.waterTileFlip)=phase;
        }
    }
    private void DrawSea(SpriteBatch b)
    {
        if(Docked)
        {
            var portOffset=Game1.GlobalToLocal(Game1.viewport,Vector2.Zero);
            DrawDockBackdrop(b,portOffset);
            DrawBerthedShip(b,portOffset+new Vector2(17*64,13*64));
            return;
        }
        surface??=Helper.ModContent.Load<Texture2D>("assets/surface.png");
        details??=Helper.ModContent.Load<Texture2D>("assets/swell.png");
        hull??=Helper.ModContent.Load<Texture2D>("assets/boat.png");
        var view=Game1.viewport;
        var offset=Game1.GlobalToLocal(view,Vector2.Zero)-new Vector2(0,DeckLift);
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
        var bow=offset+new Vector2(17*64,13*64+Rise);
        b.Draw(details,bow+new Vector2(448,524-Rise/3),new Rectangle(0,0,228,50),Color.White,Pitch,new Vector2(114,15),4,SpriteEffects.None,0);
        // Buildings holds invisible collision tiles. Keep all artwork behind the rod and line.
        DrawVessel(b,hull,Flag,new Rectangle((int)bow.X,(int)bow.Y,896,576),BoatTint,Pitch);

        // Foam rolls off the raised bow, then runs along the waterline.
        spray??=Helper.ModContent.Load<Texture2D>("assets/spray.png");
        float beat=(float)(Cycle%1);
        void Splash(float age,float x,float size)
        {
            if(age<0 || age>=1)return;
            int frame=(int)(age*20);
            var anchor=bow+new Vector2(448,380)+Vector2.Transform(new Vector2(x,145),Matrix.CreateRotationZ(Pitch));
            b.Draw(spray,anchor,new Rectangle(frame%5*96,frame/5*64,96,64),
                tint*(.9f*(1-age*age)),Pitch,new Vector2(42,47),size,SpriteEffects.None,0);
        }
        Splash(beat*3.4f,337,3.5f);
        Splash((beat-.13f)*4,155,1.7f);
        Splash((beat-.34f)*4,-281,1.5f);
    }
}
