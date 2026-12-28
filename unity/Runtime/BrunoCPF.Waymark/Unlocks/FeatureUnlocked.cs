namespace BrunoCPF.Waymark.Unlocks
{
    /// <summary>
    /// The player gained a feature. A feature that stays unlocked does this once per game; one that follows its
    /// condition does it every time it comes back.
    /// </summary>
    public sealed class FeatureUnlocked : Change
    {
        internal FeatureUnlocked(FeatureId feature) => Feature = feature;

        public FeatureId Feature { get; }
    }
}
