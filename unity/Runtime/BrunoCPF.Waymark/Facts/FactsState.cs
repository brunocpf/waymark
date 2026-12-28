using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark
{
    /// <summary>What <see cref="GameFacts"/> saves: plain data for any serializer, JsonUtility included.</summary>
    [Serializable]
    public sealed class FactsState
    {
        internal const int CurrentVersion = 1;

        public int version;
        public List<string> flags = new List<string>();
        public List<TallyState> tallies = new List<TallyState>();
    }

    /// <summary>One running total.</summary>
    [Serializable]
    public sealed class TallyState
    {
        public string key = "";
        public long total;
    }
}
