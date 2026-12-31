using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    internal static float Dusk
    {
        get
        {
            static int Minutes(int t)=>t/100*60+t%100;
            int begin=Minutes(Game1.getStartingToGetDarkTime(Game1.currentLocation));
            int end=Minutes(Game1.getTrulyDarkTime(Game1.currentLocation));
            float now=Minutes(Game1.timeOfDay)+10f*Game1.gameTimeInterval/Math.Max(1,Game1.realMilliSecondsPerGameTenMinutes);
            return MathHelper.SmoothStep(0,1,Math.Clamp((now-begin)/(end-begin),0,1));
        }
    }

    internal static Color BoatTint=>Color.Lerp(Color.White,new Color(124,147,202),Dusk);
    private const string StillKey=Sea.Key+"steadyDeck";
    internal static bool SteadyDeck
    {
        get=>Game1.player.modData.ContainsKey(StillKey);
        set
        {
            if(value)Game1.player.modData[StillKey]="1";
            else Game1.player.modData.Remove(StillKey);
        }
    }
    internal static int Heave
    {
        get
        {
            return SteadyDeck?0:(int)Math.Round(3*Math.Sin(Phase));
        }
    }

    // World-space deck pivot. The camera follows the height at the farmer's feet,
    // so tools and held items follow the roll without moving collision boxes.
    private static double Cycle=>Game1.currentGameTime.TotalGameTime.TotalSeconds*.3;
    private static double Phase=>Cycle%1*Math.Tau;
    private static float Strength=>SteadyDeck||Docked?0f:1f+.025f*(Active.Value?.Region??0);
    // Keep the crest timing but let the hull ease through both turning points.
    private static float Pitch=>(float)(-.018*Math.Cos(Phase))*Strength;
    private static int Rise=>(int)Math.Round(-9*Strength*Math.Sin(Phase));
    private static int DeckLift=>Rise+(int)Math.Round((Game1.player.GetBoundingBox().Center.X-1536)*Math.Tan(Pitch));
    // Other farmers may be at the opposite end of the pitching deck.
    private static void BeginCrewDraw(Farmer __instance,out int? __state)
    {
        __state=null;
        if(Game1.currentLocation?.Name!=Boat||__instance==Game1.player||__instance.currentLocation?.Name!=Boat)return;
        __state=Game1.viewport.Y;
        Game1.viewport.Y-=(int)Math.Round((__instance.GetBoundingBox().Center.X-Game1.player.GetBoundingBox().Center.X)*Math.Tan(Pitch));
    }
    private static void EndCrewDraw(int? __state)
    {
        if(__state.HasValue)Game1.viewport.Y=__state.Value;
    }
    private readonly record struct SeaView(int Y,Color Ambient,Color Outdoor);
    // Offset only the render camera. The ocean cancels this offset, so the deck,
    // farmer, shadows, tool and line move as one without altering gameplay coordinates.
    private static void BeginSwell(out SeaView? __state)
    {
        __state=null;
        if(Game1.currentLocation?.Name!=Boat||Docked)return;
        __state=new(Game1.viewport.Y,Game1.ambientLight,Game1.outdoorLight);
        Game1.viewport.Y-=DeckLift;
        // Stardew subtracts the squared lightmap. Limit the blue cast over deep water.
        float dusk=Dusk;
        if(dusk>0)
        {
            var light=new Color(100,81,56)*dusk;
            Game1.ambientLight=light;
            Game1.outdoorLight=light;
        }
    }
    private static void EndSwell(SeaView? __state)
    {
        if(__state is not { } saved)return;
        Game1.viewport.Y=saved.Y;
        Game1.ambientLight=saved.Ambient;
        Game1.outdoorLight=saved.Outdoor;
    }

    private static Texture2D? windowLight;
    private void DrawVessel(SpriteBatch b,Vector2 origin,Color tint)
    {
        var art=hull!;
        DrawVessel(b,art,Flag,new Rectangle((int)origin.X,(int)origin.Y,art.Width*4,art.Height*4),tint);
    }
    internal static void DrawVessel(SpriteBatch b,Texture2D art,Texture2D flag,Rectangle bounds,Color tint,float angle=0)
    {
        var pivot=new Vector2(bounds.Center.X,bounds.Center.Y+(angle==0?0:92));
        void Part(Texture2D image,Rectangle target,Rectangle? source,Color color)
        {
            var scale=new Vector2(target.Width/(float)(source?.Width??image.Width),target.Height/(float)(source?.Height??image.Height));
            b.Draw(image,pivot,source,color,angle,(pivot-target.Location.ToVector2())/scale,scale,SpriteEffects.None,0);
        }
        Part(art,bounds,null,tint);
        float dusk=Dusk;
        if(dusk>0)
        {
            windowLight??=MakeLight(art);
            var lit=new Rectangle(bounds.X,bounds.Y+(32*bounds.Height+72)/144,
                (windowLight.Width*bounds.Width+112)/224,(windowLight.Height*bounds.Height+72)/144);
            Part(windowLight,lit,null,Color.White*dusk);
        }
        var (target,frame)=Pennant.Frame(flag,bounds);
        Part(flag,target,frame,tint);
    }
    // Derive a premultiplied light mask from the existing wood and glass pixels once.
    private static Texture2D MakeLight(Texture2D art)
    {
        const int w=92,h=64;
        var pixels=new Color[w*h];
        art.GetData(0,new Rectangle(0,32,w,h),pixels,0,pixels.Length);
        for(int i=0;i<pixels.Length;i++)
        {
            int x=i%w,y=i/w+32;
            float Light(int cx,int cy,float radius)
            {
                float dx=x-cx,dy=y-cy;
                float a=Math.Max(0,1-(dx*dx+dy*dy)/(radius*radius));
                return a*a;
            }
            var c=pixels[i];
            float glow=Math.Max(Light(20,55,20),Math.Max(Light(56,55,21),Light(40,49,18)));
            glow=Math.Max(glow,.58f*Light(40,70,24));
            bool lit=c.R>188 && c.G>90 && (y>=50 && y<=61 && (x>=13&&x<=26||x>=49&&x<=62||x>=37&&x<=43)
                || x>=38&&x<=43&&y>=44&&y<=49);
            pixels[i]=lit?c:new Color(Math.Min(255,c.R+45),(int)(c.G*.9f),(int)(c.B*.65f))*(glow*.66f*c.A/255f);
        }
        var texture=new Texture2D(art.GraphicsDevice,w,h);
        texture.SetData(pixels);
        return texture;
    }
}
