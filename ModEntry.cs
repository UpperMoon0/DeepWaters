using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Tools;

namespace DeepWaters;

public interface IValleySkills
{
    void RegisterSkill(string json, string provider);
    int GetLevel(string id);
    string? GetChoice(string id, int level);
}

public sealed class Settings
{
    public SButton BoardKey { get; set; } = SButton.B;
}

public sealed partial class ModEntry : Mod
{
    private IValleySkills api = null!;
    private Settings settings = null!;
    partial void RegisterChecks();
    public override void Entry(IModHelper helper)
    {
        settings = helper.ReadConfig<Settings>();
        RegisterChecks();
        helper.Events.Content.AssetRequested += Assets;
        helper.Events.GameLoop.GameLaunched += (_, _) =>
        {
            api = helper.ModRegistry.GetApi<IValleySkills>("NsTut.ValleySkills")!;
            api.RegisterSkill(File.ReadAllText(Path.Combine(helper.DirectoryPath,"skills.json")), ModManifest.Name);
        };
        helper.Events.GameLoop.DayStarted += (_, _) => Invite();
        helper.Events.GameLoop.OneSecondUpdateTicked += (_, _) =>
        {
            if (Context.IsPlayerFree) Invite();
        };
        helper.Events.Input.ButtonPressed += (_, e) =>
        {
            if (!Context.IsPlayerFree || Game1.currentLocation.Name != "Beach" ||
                e.Button != settings.BoardKey || helper.Input.IsSuppressed(e.Button)) return;
            helper.Input.Suppress(e.Button);
            if (api.GetLevel("Fishing") < 11) Game1.showRedMessage("Offshore trips unlock at Fishing 11.");
            else if (!Game1.player.Items.Any(i => i is FishingRod)) Game1.showRedMessage("Bring a fishing rod to board.");
            else Game1.activeClickableMenu = new Voyage(api, helper);
        };
        helper.Events.Display.RenderedHud += (_, e) =>
        {
            if (Context.IsPlayerFree && Game1.currentLocation.Name == "Beach" && api.GetLevel("Fishing") >= 11)
                StardewValley.Menus.IClickableMenu.drawHoverText(e.SpriteBatch, $"{settings.BoardKey}  Board the Tidefin",
                    Game1.smallFont, overrideX: 12, overrideY: 90);
        };
    }

    private void Invite()
    {
        if (!Context.IsWorldReady || Game1.player.modData.ContainsKey(Sea.Key+"invite") || api.GetLevel("Fishing") < 11) return;
        Game1.player.modData[Sea.Key+"invite"] = "1";
        Game1.addHUDMessage(new HUDMessage($"Willy: Bring a rod to the Beach and press {settings.BoardKey} to sail!", 2));
    }

    private static void Assets(object? sender, AssetRequestedEventArgs e)
    {
        const string texture = "Mods/NsTut.DeepWaters/Catch";
        if (e.NameWithoutLocale.IsEquivalentTo(texture))
            e.LoadFromModFile<Texture2D>("assets/catch.png", AssetLoadPriority.Exclusive);
        if (e.NameWithoutLocale.IsEquivalentTo("Data/Objects"))
            e.Edit(a =>
            {
                var data = a.AsDictionary<string,ObjectData>().Data;
                for (int i=0; i<Sea.Species.Length; i++)
                {
                    var fish = Sea.Species[i];
                    data[Sea.Id(i)] = new ObjectData {
                        Name=Sea.Id(i), DisplayName=fish.Name, Description=fish.Note,
                        Texture=texture, SpriteIndex=i, Type="Basic", Category=i==17 ? -8 : -4,
                        Price=fish.Price, ExcludeFromRandomSale=true, ExcludeFromShippingCollection=true
                    };
                }
            });
    }
}
