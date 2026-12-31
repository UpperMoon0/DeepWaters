using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.GameData;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private readonly PerScreen<bool?> atSeaMusic=new(()=>null);
    private static bool PortRoom(GameLocation? place)=>place!=null&&Aboard(place.Name)&&Docked;
    private void InstallPortMusic()
    {
        var patcher=new Harmony(ModManifest.UniqueID);
        patcher.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.GetLocationSpecificMusic)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(PortTrack)));
        patcher.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.HandleMusicChange)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(KeepPierMusic)));
        patcher.Patch(AccessTools.Method(typeof(GameLocation),nameof(GameLocation.checkForMusic)),
            prefix:new HarmonyMethod(typeof(ModEntry),nameof(PortAmbience)));
        Helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>atSeaMusic.ResetAllScreens();
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>SyncShipMusic();
    }

    private static bool PortTrack(GameLocation __instance,ref string? __result)
    {
        if(!PortRoom(__instance)||Game1.getLocationFromName("Beach") is not {} beach)return true;
        __result=beach.GetLocationSpecificMusic();
        return false;
    }

    private static bool KeepPierMusic(GameLocation? __0,GameLocation __1)
    {
        // Crossing the plank or entering the moored cabin isn't a new music
        // context. Don't restart a song, or break intentional vanilla silence.
        if(!PortRoom(__0)&&!PortRoom(__1))return true;
        return __0==null||__0==__1||!(__0.Name=="Beach"||PortRoom(__0))||!(__1.Name=="Beach"||PortRoom(__1));
    }

    private static bool PortAmbience(GameLocation __instance,Microsoft.Xna.Framework.GameTime __0)
    {
        if(!PortRoom(__instance)||Game1.getLocationFromName("Beach") is not {} beach)return true;
        beach.checkForMusic(__0);
        return false;
    }

    private void SyncShipMusic()
    {
        if(!Context.IsWorldReady||Game1.currentLocation is not {} room||!Aboard(room.Name))
        {atSeaMusic.Value=null;return;}
        if(Game1.eventUp||Game1.fadeToBlack||Game1.locationRequest!=null)return;
        bool offshore=!Docked;
        var previous=atSeaMusic.Value;
        if(previous==offshore)return;
        atSeaMusic.Value=offshore;
        // Sailing and docking can change the region in place, with no warp.
        // Let vanilla choose the beach track again on return.
        var beach=Game1.getLocationFromName("Beach");
        if(offshore)
        {
            if(Game1.getMusicTrackName(MusicContext.SubLocation)!=OffshoreTheme)
                GameLocation.HandleMusicChange(beach,room);
        }
        else if(previous==true||Game1.getMusicTrackName(MusicContext.SubLocation)==OffshoreTheme)
        {
            if(Game1.getMusicTrackName(MusicContext.SubLocation)==OffshoreTheme)
                Game1.stopMusicTrack(MusicContext.SubLocation);
            GameLocation.HandleMusicChange(null,beach);
        }
    }
}
