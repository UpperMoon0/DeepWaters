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
    public SButton GuideKey { get; set; } = SButton.G;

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
        InstallFishing();
        InstallOcean();
        InstallRarities();
        helper.Events.Content.AssetRequested += Assets;
        helper.Events.GameLoop.GameLaunched += (_, _) =>
        {
            api = helper.ModRegistry.GetApi<IValleySkills>("NsTut.ValleySkills")!;
            api.RegisterSkill(File.ReadAllText(Path.Combine(helper.DirectoryPath,"skills.json")), ModManifest.Name);
            RegisterNotes();
        };
        InstallDock(helper);
        InstallCrew();
        InstallCabin();
    }
    private void Assets(object? sender, AssetRequestedEventArgs e)
    {
        if(e.NameWithoutLocale.IsEquivalentTo("Data/Locations"))
            e.Edit(a=>a.AsDictionary<string,StardewValley.GameData.Locations.LocationData>().Data[Boat]=new()
            {
                DisplayName="Tidefin", CreateOnLoad=new() { MapPath=Helper.ModContent.GetInternalAssetName("assets/Tidefin.tmx").BaseName }
            });
        if(e.NameWithoutLocale.IsEquivalentTo("Data/Locations"))
            e.Edit(a=>a.AsDictionary<string,StardewValley.GameData.Locations.LocationData>().Data[Cabin]=new()
            {
                DisplayName="Tidefin Cabin",CreateOnLoad=new() {Type=typeof(StardewValley.Locations.DecoratableLocation).FullName,MapPath=Helper.ModContent.GetInternalAssetName("assets/Cabin.tmx").BaseName}
            });
        if(e.NameWithoutLocale.IsEquivalentTo(ChartLayout.WaterAsset))
            e.LoadFrom(()=>Helper.Data.ReadJsonFile<ChartLayout>("assets/chart.json")!.RenderWater(),AssetLoadPriority.Exclusive);
        if(e.NameWithoutLocale.IsEquivalentTo("Data/Fish"))
            e.Edit(a=>{
                var fish=a.AsDictionary<string,string>().Data;
                for(int i=0;i<17;i++) fish[Sea.Id(i)]=Voyage.FishData(i);
            });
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
                        Price=fish.Price, ExcludeFromRandomSale=true, ExcludeFromFishingCollection=true, ExcludeFromShippingCollection=true
                    };
                }
            });
    }
}
