using YoFaUnityPlugin.YoFaGameServices.Ads;

namespace YoFaUnityPlugin
{
    /// <summary>Neutral Ads placement value types. Project-owned values live in the project configuration SO.</summary>
    public static class AdsCatalogCore
    {
        public readonly struct ChannelPlacement
        {
            public readonly string StorePlacementId;
            public readonly string RewardItemId;
            public readonly int RewardQuantity;
            public readonly AdFormat Format;

            public ChannelPlacement(string storePlacementId, string rewardItemId, int rewardQuantity, AdFormat format)
            {
                StorePlacementId = storePlacementId;
                RewardItemId = rewardItemId;
                RewardQuantity = rewardQuantity;
                Format = format;
            }
        }

        public readonly struct PlacementId
        {
            public readonly string Id;
            public readonly ChannelPlacement Apple;
            public readonly ChannelPlacement GooglePlay;
            public readonly ChannelPlacement Steam;

            public PlacementId(string id, ChannelPlacement apple, ChannelPlacement googlePlay, ChannelPlacement steam)
            {
                Id = id;
                Apple = apple;
                GooglePlay = googlePlay;
                Steam = steam;
            }
        }
    }
}
