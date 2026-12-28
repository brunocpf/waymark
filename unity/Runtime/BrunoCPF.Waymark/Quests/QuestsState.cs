using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>What <see cref="QuestJournal"/> saves: plain data for any serializer, JsonUtility included.</summary>
    [Serializable]
    public sealed class QuestsState
    {
        internal const int CurrentVersion = 1;

        public int version;
        public List<QuestState> quests = new List<QuestState>();

        /// <summary>The followed quest's id; empty for none.</summary>
        public string tracked = "";

        /// <summary>The last <see cref="QuestView.Order"/> given.</summary>
        public long order;
    }

    /// <summary>One quest's progress.</summary>
    [Serializable]
    public sealed class QuestState
    {
        public string id = "";

        /// <summary>A <see cref="QuestStatus"/> by name.</summary>
        public string status = "";

        /// <summary>The step's id; empty once completed.</summary>
        public string step = "";

        /// <summary>The number each goal of the step saves, in order.</summary>
        public List<long> goals = new List<long>();

        public int completed;
        public bool isNew;
        public long order;
    }
}
