using R3;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;

namespace BrunoCPF.Waymark.Reactive
{
    /// <summary>The optional R3 assembly: live values and streams over the same objects.</summary>
    public static class WaymarkObservables
    {
        public static Observable<Change> Changes(this GameFacts facts) => throw null!;
        /// <summary>The current state, then every new one.</summary>
        public static Observable<FeatureState> Observe(this FeatureUnlocks unlocks, FeatureId id) => throw null!;
        public static Observable<QuestView> Observe(this QuestJournal journal, QuestId id) => throw null!;
    }
}
