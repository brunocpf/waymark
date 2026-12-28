using System;
using System.Collections.Generic;

namespace BrunoCPF.Waymark
{
    /// <summary>A part that keeps itself current as facts change: unlocks, quests and milestones.</summary>
    internal interface IFactsSystem
    {
        /// <summary>Something happened. The totals already hold what it added, which is passed too.</summary>
        void Hear(object happened, IReadOnlyDictionary<string, long> added);

        /// <summary>
        /// Reads the facts again and commits what follows; true when anything moved, so the others look again. When a
        /// rule throws, what's committed so far must be sound on its own, and the next call carries on.
        /// </summary>
        bool Settle();

        /// <summary>Everything settled: queue the notifications for what's different since the last time.</summary>
        void Publish(Action<Action> notify);
    }
}
