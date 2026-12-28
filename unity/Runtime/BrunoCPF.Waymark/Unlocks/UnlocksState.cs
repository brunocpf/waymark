using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark.Unlocks
{
    /// <summary>What <see cref="FeatureUnlocks"/> saves: plain data for any serializer, JsonUtility included.</summary>
    [Serializable]
    public sealed class UnlocksState
    {
        internal const int CurrentVersion = 1;

        public int version;

        /// <summary>The features that stay unlocked, by id.</summary>
        public List<string> unlocked = new List<string>();
    }
}
