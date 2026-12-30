using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal static class Pennant
{
    // The hoist stays attached to the rope at (48, 6) on the 224 x 144 hull.
    internal static (Rectangle,Rectangle) Frame(Texture2D strip,Rectangle hull)
    {
        const int width=24;
        int frame=(int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds/66.667 % (strip.Width/width));
        var target=new Rectangle(hull.X+(48*hull.Width+112)/224,hull.Y,
            (width*hull.Width+112)/224,(strip.Height*hull.Height+72)/144);
        return (target,new Rectangle(frame*width,0,width,strip.Height));
    }
}
