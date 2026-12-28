using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using BrunoCPF.Waymark.Unlocks;
using R3;

namespace BrunoCPF.Waymark.Reactive
{
    /// <summary>
    /// The same facts, unlocks, quests and milestones as R3 streams. An <c>Observe</c> gives the current value at once,
    /// then each new one. None of them completes; dispose the subscription.
    /// </summary>
    public static class WaymarkObservables
    {
        /// <summary>Every change, one by one, once the report that caused it has settled.</summary>
        public static Observable<Change> Changes(this GameFacts facts)
        {
            _ = facts ?? throw new ArgumentNullException(nameof(facts));
            return Observable.Create<Change>(observer =>
            {
                void Hear(IReadOnlyList<Change> changes)
                {
                    foreach (Change change in changes)
                    {
                        observer.OnNext(change);
                    }
                }

                facts.Settled += Hear;
                return Disposable.Create(() => facts.Settled -= Hear);
            });
        }

        /// <summary>Whether a flag is set.</summary>
        public static Observable<bool> Observe(this GameFacts facts, Flag flag)
        {
            _ = facts ?? throw new ArgumentNullException(nameof(facts));
            if (string.IsNullOrEmpty(flag.Value))
            {
                throw new ArgumentException("A name can't be empty.", nameof(flag));
            }

            return Follow<IReadOnlyList<Change>, bool>(
                () => facts.Has(flag),
                hear => facts.Settled += hear,
                hear => facts.Settled -= hear);
        }

        /// <summary>How a feature stands.</summary>
        /// <exception cref="ArgumentException">There's no such feature.</exception>
        public static Observable<FeatureState> Observe(this FeatureUnlocks unlocks, FeatureId id)
        {
            _ = (unlocks ?? throw new ArgumentNullException(nameof(unlocks)))[id];
            return Observable.Create<FeatureState>(observer =>
            {
                void Hear(FeatureId changed, FeatureState state)
                {
                    if (changed == id)
                    {
                        observer.OnNext(state);
                    }
                }

                unlocks.Changed += Hear;
                observer.OnNext(unlocks[id]);
                return Disposable.Create(() => unlocks.Changed -= Hear);
            }).DistinctUntilChanged();
        }

        /// <summary>How a quest stands, offered or not.</summary>
        /// <exception cref="ArgumentException">There's no such quest.</exception>
        public static Observable<QuestView> Observe(this QuestJournal journal, QuestId id)
        {
            _ = (journal ?? throw new ArgumentNullException(nameof(journal)))[id];
            return Follow<QuestView, QuestView>(
                () => journal[id],
                hear => journal.Changed += hear,
                hear => journal.Changed -= hear,
                view => view.Quest.Id == id);
        }

        /// <summary>How a milestone stands.</summary>
        /// <exception cref="ArgumentException">There's no such milestone.</exception>
        public static Observable<MilestoneView> Observe(this MilestoneBoard board, string id)
        {
            _ = (board ?? throw new ArgumentNullException(nameof(board)))[id];
            return Follow<MilestoneView, MilestoneView>(
                () => board[id],
                hear => board.Changed += hear,
                hear => board.Changed -= hear,
                view => view.Milestone.Id == id);
        }

        // Listens before reading the current value, so nothing is missed; a value heard twice is given once.
        private static Observable<TValue> Follow<TEvent, TValue>(
            Func<TValue> read,
            Action<Action<TEvent>> listen,
            Action<Action<TEvent>> stop,
            Func<TEvent, bool>? concerns = null) =>
            Observable.Create<TValue>(observer =>
            {
                void Hear(TEvent happened)
                {
                    if (concerns is null || concerns(happened))
                    {
                        observer.OnNext(read());
                    }
                }

                listen(Hear);
                observer.OnNext(read());
                return Disposable.Create(() => stop(Hear));
            }).DistinctUntilChanged();
    }
}
