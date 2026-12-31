using System.Reflection.Emit;
using HarmonyLib;
using StardewValley;
using StardewValley.Menus;

namespace DeepWaters;

internal readonly record struct ReelZone(float Top,int Height)
{
    internal const int Track=568,Core=96;
    internal const float EdgeRate=.35f;
    internal float Bottom=>Top+Height;
    internal bool Covers(float y)=>y>=Top&&y<Bottom;

    internal static int OffshoreHeight(int raw)=>Math.Min(Track,raw<=176?raw:176+(raw-176)/2);

    // Center in open water. Within a wing's width of either stop, slide
    // the core to the rail, so even a fish pinned to the end is reachable.
    internal static ReelZone At(float top,int height)
    {
        int core=Math.Min(Core,height);
        float wing=(height-core)*.5f;
        float travel=Track-height;
        top=Math.Clamp(top,0,travel);
        float offset=wing+Math.Max(0,wing-(travel-top))-Math.Max(0,wing-top);
        return new(top+offset,core);
    }

    internal float Rate(float fish)=>Covers(Math.Clamp(fish,0,Track-1))?1f:EdgeRate;
}

public sealed partial class ModEntry
{
    // Scale the positive increment before Stardew clamps progress and
    // resolves the catch. Don't touch misses, perfects, treasure or bait.
    // Match only BobberBar.update's native += 0.002f, not its escape code.
    private static IEnumerable<CodeInstruction> AdjustReelGain(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var progress=AccessTools.Field(typeof(BobberBar),nameof(BobberBar.distanceFromCatching));
        for(int i=1;i+2<code.Count;i++)
        {
            if(!code[i-1].LoadsField(progress)||code[i].opcode!=OpCodes.Ldc_R4
                ||!Equals(code[i].operand,.002f)||code[i+1].opcode!=OpCodes.Add||!code[i+2].StoresField(progress))continue;
            code.InsertRange(i+1,new[]{new CodeInstruction(OpCodes.Ldarg_0),
                CodeInstruction.Call(typeof(ModEntry),nameof(ReelGain))});
            break;
        }
        return code;
    }

    private static float ReelGain(float gain,BobberBar bar)
    {
        if(Active.Value is not {} voyage||!voyage.OwnsBar(bar)
            ||Game1.currentLocation?.Name!=Boat||!AtSea(Game1.player))return gain;
        return gain*ReelZone.At(bar.bobberBarPos,bar.bobberBarHeight).Rate(bar.bobberPosition+24);
    }
}

internal sealed partial class Voyage
{
    internal bool OwnsBar(BobberBar bar)=>tuned==bar;
}
