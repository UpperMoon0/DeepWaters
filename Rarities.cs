using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Objects;
using StardewValley.Menus;
using StardewValley.Tools;

namespace DeepWaters;

internal record Rarity(string Id, string Name, string Map, string Water, int Start, int End,
    string Hours, int Price, int Difficulty, string Motion, int MinSize, int MaxSize, string Hint)
{
    internal string ItemId => "NsTut.DeepWaters_"+Id;
    internal string TodayKey => Sea.Key+"landed/"+Id;
    internal bool Landed => Game1.player.modData.TryGetValue(TodayKey,out var value) && value==Game1.stats.DaysPlayed.ToString();
    internal bool Available => Game1.player.fishingLevel.Value>=10 && !Landed
        && Game1.timeOfDay>=Start && Game1.timeOfDay<End
        && (Map!="WitchSwamp" || Game1.MasterPlayer.mailReceived.Contains("henchmanGone"));

    internal static readonly Rarity[] All={
        new("MirageVeil","Mirage Veil","Desert","Desert, northwest pond",1000,1800,"10 am to 6 pm",
            3200,108,"mixed",20,38,"Follow the brightest fish. A second decoy joins at 50%."),
        new("BramblePike","Bramble Pike","Woods","Secret Woods pond",600,1200,"6 am to noon",
            2650,96,"mixed",36,58,"The leaves point where the pike will dash next."),
        new("Wickfin","Wickfin","WitchSwamp","Witch's Swamp",1800,2600,"6 pm to 2 am",
            3800,112,"mixed",16,33,"Blue fire shrinks the bar. Keep the fish centered.")
    };
    internal static int Index(string id)=>Array.FindIndex(All,f=>f.ItemId==id);
}

public sealed partial class ModEntry
{
    private const string RareTexture="Mods/NsTut.DeepWaters/Rarities";
    private readonly PerScreen<Encounter?> encounter=new(()=>null);

    private void InstallRarities()
    {
        foreach (var fish in Rarity.All)
            GameStateQuery.Register(fish.ItemId+"_AVAILABLE",(_,_)=>fish.Available);

        Helper.Events.Content.AssetRequested+=RareAssets;
        Helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Context.IsPlayerFree || Helper.Input.IsSuppressed(e.Button) || e.Button!=settings.GuideKey ||
                Game1.player.CurrentTool is not FishingRod || Game1.player.fishingLevel.Value<10) return;
            Helper.Input.Suppress(e.Button);
            Learn("shore");
            Game1.activeClickableMenu=new RareGuide(Helper);
        };
        Helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Context.IsPlayerFree || Game1.player.CurrentTool is not FishingRod || Game1.player.fishingLevel.Value<10) return;
            var fish=Rarity.All.FirstOrDefault(f=>f.Map==Game1.currentLocation?.Name);
            if(fish==null) return;
            string status=fish.Landed?"Landed today":fish.Available?"Active now":fish.Map=="WitchSwamp" &&
                !Game1.MasterPlayer.mailReceived.Contains("henchmanGone")?"Help the henchman first":fish.Hours;
            IClickableMenu.drawHoverText(e.SpriteBatch,$"{settings.GuideKey}  Rare fish   |   {status}",
                Game1.smallFont,overrideX:12,overrideY:90);
        };
        Helper.Events.GameLoop.UpdateTicked+=(_,_)=>{
            if(Game1.activeClickableMenu is not BobberBar bar)
            {
                encounter.Value=null;
                return;
            }
            if(encounter.Value?.Bar!=bar)
            {
                int index=Rarity.Index(bar.whichFish);
                if(index<0) { encounter.Value=null;return; }
                Learn("rare"+index);
                encounter.Value=new Encounter(bar,index);
            }
            encounter.Value.Advance();
        };
        Helper.Events.Display.RenderedActiveMenu+=(_,e)=>{
            if(encounter.Value is { } fight && Game1.activeClickableMenu==fight.Bar)
                fight.Draw(e.SpriteBatch,Helper.ModContent.Load<Texture2D>("assets/rarities.png"));
        };
    }

    private static void RareAssets(object? sender,AssetRequestedEventArgs e)
    {
        var asset=e.NameWithoutLocale;
        if(asset.IsEquivalentTo(RareTexture))
            e.LoadFromModFile<Texture2D>("assets/rarities.png",AssetLoadPriority.Exclusive);
        if(asset.IsEquivalentTo("Data/Objects")) e.Edit(a=>{
            var objects=a.AsDictionary<string,ObjectData>().Data;
            for(int i=0;i<Rarity.All.Length;i++)
            {
                var f=Rarity.All[i];
                objects[f.ItemId]=new ObjectData {
                    Name=f.ItemId, DisplayName=f.Name, Description=f.Hint, Type="Basic", Category=-4,
                    Price=f.Price, Texture=RareTexture, SpriteIndex=i, ExcludeFromRandomSale=true,
                    ExcludeFromFishingCollection=true, ExcludeFromShippingCollection=true
                };
            }
        });
        if(asset.IsEquivalentTo("Data/Fish")) e.Edit(a=>{
            var data=a.AsDictionary<string,string>().Data;
            foreach(var f in Rarity.All)
                data[f.ItemId]=$"{f.Name}/{f.Difficulty}/{f.Motion}/{f.MinSize}/{f.MaxSize}/{f.Start} {f.End}/spring summer fall winter/both/1 .1 2 .1/0/.1/.1/10";
        });
        if(asset.IsEquivalentTo("Data/Locations")) e.Edit(a=>{
            var locations=a.AsDictionary<string,LocationData>().Data;
            foreach(var f in Rarity.All)
            {
                if(!locations.TryGetValue(f.Map,out var location)) continue;
                location.Fish.Add(new SpawnFishData {
                    Id=f.ItemId,ItemId="(O)"+f.ItemId,Condition=f.ItemId+"_AVAILABLE",
                    MinFishingLevel=10,CanUseTrainingRod=false,CanBeInherited=false,
                    MinDistanceFromShore=f.Map=="Desert"?1:0,
                    Precedence=-5,Chance=.12f,CuriosityLureBuff=.08f,IsBossFish=true,
                    IgnoreFishDataRequirements=true
                });
            }
        });
    }
}

// Each fight belongs to one native BobberBar. The game remains responsible for
// input, progress, quality, treasure and every successful or missed catch.
internal sealed class Encounter
{
    internal readonly BobberBar Bar;
    private readonly int species;
    private int tick, direction, removed;
    internal int Copies => species==0 ? (Bar.distanceFromCatching>=.5f?2:1) : 0;
    internal Encounter(BobberBar bar,int index) { Bar=bar; species=index; }
    private bool Playing => Bar.scale>=1 && !Bar.fadeIn && !Bar.fadeOut;
    private int Cycle => tick%216;

    internal void Advance()
    {
        if(!Playing) return;
        tick++;
        if(species==1) AdvancePike();
        if(species==2)
        {
            // Remove only our contribution, preserving buffs and tackle.
            int full=Bar.bobberBarHeight+removed;
            float pulse=Math.Clamp(Math.Min(Cycle-108,198-Cycle)/18f,0,1);
            int cut=(int)(full*.30f*pulse);
            Bar.bobberBarHeight=full-cut;
            Bar.bobberBarPos=Math.Clamp(Bar.bobberBarPos+(cut-removed)*.5f,0,568-Bar.bobberBarHeight);
            removed=cut;
        }
    }

    private const int Windup=18, Burst=12;
    private int warningAt=86;
    private float launch, destination;
    private bool Warning => tick>=warningAt && tick<warningAt+Windup;

    private void AdvancePike()
    {
        int frame=tick-warningAt;
        if(frame<0) return;
        if(frame==0) direction=Bar.bobberPosition>266 ? -1 : 1;
        if(frame<Windup)
        {
            // Coil away from the arrows instead of resting in the catch bar.
            Bar.bobberTargetPosition=Bar.bobberPosition;
            Bar.bobberSpeed=-direction*1.65f;
            return;
        }

        int step=frame-Windup;
        if(step==0)
        {
            launch=Bar.bobberPosition;
            destination=Math.Clamp(launch+direction*360,4,528);
        }
        if(step<Burst)
        {
            // The native bar damps speed every tick. Steer toward the next
            // point of the burst so random retargets cannot cancel it.
            float t=(step+1f)/Burst;
            float next=MathHelper.Lerp(launch,destination,t*(1.65f-.65f*t));
            Bar.bobberTargetPosition=Bar.bobberPosition;
            Bar.bobberSpeed=Math.Clamp((next-Bar.bobberPosition)*1.25f,-64,64);
            return;
        }
        Bar.bobberSpeed*=.15f;
        Bar.bobberTargetPosition=-1;
        warningAt=tick+Game1.random.Next(118,161);
    }

    internal void Draw(SpriteBatch b,Texture2D icons)
    {
        if(!Playing) return;
        Game1.StartWorldDrawInUI(b);
        try
        {
            Vector2 origin=new Vector2(Bar.xPositionOnScreen+82,Bar.yPositionOnScreen+36)+Bar.everythingShake;
            if(species==0)
            {
                float first=266+222*MathF.Sin(tick*.039f+.6f);
                for(int i=0;i<Copies;i++)
                {
                    float y=i==0 ? first : 266+248*MathF.Sin(tick*.047f+3.4f);
                    float separation=Math.Abs(y-Bar.bobberPosition);
                    if(i==1) separation=Math.Min(separation,Math.Abs(y-first));
                    float opacity=.70f*Math.Clamp((separation-36)/25,0,1);
                    if(opacity<=0) continue;
                    b.Draw(Game1.mouseCursors,origin+new Vector2(0,y),new Rectangle(Bar.bossFish?634:614,1840,20,20),
                        Color.White*opacity,0,new Vector2(10),2,SpriteEffects.None,.88f);
                }
            }
            else if(species==1 && Warning)
                b.Draw(icons,origin+new Vector2(-45,Bar.bobberPosition+direction*20),new Rectangle(48,0,16,16),
                    Color.White,0,new Vector2(8),2,direction<0?SpriteEffects.None:SpriteEffects.FlipVertically,.9f);
            else if(species==2 && Cycle is >=72 and <198)
                b.Draw(icons,origin+new Vector2(-47,Bar.bobberBarPos+Bar.bobberBarHeight/2f-24),new Rectangle(64,0,16,16),
                    Color.White,0,new Vector2(8),Cycle<108?1.5f:2.4f,SpriteEffects.None,.9f);
        }
        finally {Game1.EndWorldDrawInUI(b);}
    }
}
