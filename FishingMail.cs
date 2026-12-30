using StardewValley;

namespace DeepWaters;

public sealed partial class ModEntry
{
    private const string WoodsLetter="NsTut.DeepWaters_Woods", DesertLetter="NsTut.DeepWaters_Desert",
        SwampLetter="NsTut.DeepWaters_Swamp";
    private static readonly Dictionary<string,string> FishingLetters=new()
    {
        [WoodsLetter]="Ahoy, @!^^Lost a good hook in the Secret Woods pond this morning. Watch for leaves skitterin' over the water before noon. That's a Bramble Pike. Land one and the rest lie low till tomorrow.^^Come see the anchor sign at the east end of my pier sometime.^^   -Willy[#]Leaves on the pond",
        [DesertLetter]="Hiya, @!^^I counted three fish in the pond northwest of the shop today. Then I put on my sunglasses and there was just one!^^Willy calls it a Mirage Veil. Try between 10 am and 6 pm, and keep your eye on the brightest one.^^   -Sandy[#]A trick of the light",
        [SwampLetter]="@,^^Should you see a blue flame on the water in the Witch's Swamp, leave your sword sheathed. It is a Wickfin.^^Cast after 6 pm. When the flame flares, keep the fish close to the center of your line.^^   -M. Rasmodius[#]A light in the swamp"
    };

    private static void DeliverFishingMail()
    {
        var farmer=Game1.player;
        if(farmer.fishingLevel.Value<10||Game1.mailbox.Any(FishingLetters.ContainsKey))return;
        var world=Game1.MasterPlayer.mailReceived;
        if(!farmer.mailReceived.Contains(WoodsLetter))Game1.mailbox.Add(WoodsLetter);
        else if(world.Contains("ccVault")&&!farmer.mailReceived.Contains(DesertLetter))Game1.mailbox.Add(DesertLetter);
        else if(world.Contains("henchmanGone")&&!farmer.mailReceived.Contains(SwampLetter))Game1.mailbox.Add(SwampLetter);
    }
}
