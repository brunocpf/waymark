using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>The state behind <see cref="QuestJournal"/>, and how it settles.</summary>
    internal sealed class QuestTracker : IFactsSystem
    {
        private readonly GameFacts _facts;
        private readonly QuestCatalog _catalog;
        private readonly IRewards? _rewards;
        private readonly Func<Action<QuestView>?> _changed;
        private readonly Dictionary<QuestId, Entry> _entries = new Dictionary<QuestId, Entry>();
        private readonly Dictionary<QuestId, QuestView> _published = new Dictionary<QuestId, QuestView>();
        private readonly List<QuestState> _strays = new List<QuestState>();
        private readonly List<Problem> _loadProblems = new List<Problem>();
        private Quest[] _start;
        private long _order;

        public QuestTracker(
            GameFacts facts,
            QuestCatalog catalog,
            IRewards? rewards,
            Quest[] start,
            QuestsState? saved,
            Func<Action<QuestView>?> changed)
        {
            _facts = facts;
            _catalog = catalog;
            _rewards = rewards;
            _changed = changed;
            _start = saved is null ? start : Array.Empty<Quest>();
            if (saved != null)
            {
                Load(saved);
            }
        }

        public QuestId? Tracked { get; private set; }

        public IReadOnlyList<Problem> LoadProblems => _loadProblems.AsReadOnly();

        public int TimesCompleted(QuestId id) =>
            _entries.TryGetValue(id, out Entry? entry) ? entry.Completed
            : _catalog.Find(id) is null ? throw new ArgumentException($"There's no quest \"{id}\".", nameof(id))
            : 0;

        public QuestView View(Quest quest) =>
            _entries.TryGetValue(quest.Id, out Entry? entry) ? entry.View : new QuestView(quest);

        public IReadOnlyList<QuestView> Views() =>
            _entries.Values.OrderBy(static entry => entry.Order).Select(static entry => entry.View).ToList().AsReadOnly();

        /// <summary>Never offered, or over and repeatable.</summary>
        public bool IsFresh(Quest quest) =>
            !_entries.TryGetValue(quest.Id, out Entry? entry)
            || (quest.IsRepeatable && entry.Status is QuestStatus.Completed or QuestStatus.Failed);

        public bool ConditionsHold(Quest quest) =>
            quest.OfferedWhen?.IsMet(_facts) != false && quest.ClosedWhen?.IsMet(_facts) != true;

        public void Offer(Quest quest)
        {
            Open(quest, QuestStatus.Offered);
            _facts.Record(new QuestOffered(quest));
        }

        public void Accept(Quest quest)
        {
            Open(quest, QuestStatus.Active);
            _facts.Record(new QuestAccepted(quest));
        }

        public void Claim(Quest quest)
        {
            Entry entry = _entries[quest.Id];
            entry.Status = QuestStatus.Completed;
            entry.Touch();
            _facts.Record(new QuestClaimed(quest, Give(quest)));
        }

        /// <summary>Ends an open quest without completing it.</summary>
        public void End(Quest quest, QuestStatus status)
        {
            Entry entry = _entries[quest.Id];
            if (status == QuestStatus.Offered)
            {
                Open(quest, status);
            }
            else
            {
                entry.Status = status;
                entry.Order = ++_order;
                entry.StartStep(entry.Step);
            }

            _facts.Record(new QuestEnded(quest, status));
            if (Tracked == quest.Id)
            {
                Track(null);
            }
        }

        public void MarkSeen(Quest quest)
        {
            Entry entry = _entries[quest.Id];
            entry.IsNew = false;
            entry.Touch();
        }

        public void Track(QuestId? quest)
        {
            if (Tracked != quest)
            {
                Tracked = quest;
                _facts.Record(new TrackedQuestChanged(quest));
            }
        }

        public void Hear(object happened, IReadOnlyDictionary<string, long> added)
        {
            foreach (Entry entry in Active())
            {
                var context = new GoalContext(_facts, entry.Quest, added);
                IReadOnlyList<Goal> goals = entry.Quest.Steps[entry.Step].Goals;
                for (int i = 0; i < goals.Count; i++)
                {
                    try
                    {
                        entry.Saved[i] = goals[i].OnEvent(entry.Saved[i], happened, context);
                    }
                    catch (Exception e)
                    {
                        // One broken goal mustn't keep the others from hearing it.
                        _facts.Defer(e);
                    }
                }
            }
        }

        public bool Settle()
        {
            bool moved = _start.Length > 0;
            Quest[] start = _start;
            _start = Array.Empty<Quest>();
            foreach (Quest quest in start.Where(quest => !_entries.ContainsKey(quest.Id)))
            {
                Accept(quest);
            }

            // Asked first and then closed, so a condition that throws leaves none half closed.
            List<Entry> closing = _entries.Values
                .Where(entry => entry.Status is QuestStatus.Offered or QuestStatus.Active
                    && entry.Quest.ClosedWhen?.IsMet(_facts) == true)
                .OrderBy(static entry => entry.Order)
                .ToList();
            foreach (Entry entry in closing)
            {
                End(entry.Quest, QuestStatus.Closed);
                moved = true;
            }

            foreach (Entry entry in Active())
            {
                moved |= Settle(entry);
            }

            return moved;
        }

        public void Publish(Action<Action> notify)
        {
            Delegate[] handlers = _changed()?.GetInvocationList() ?? Array.Empty<Delegate>();
            foreach (QuestView view in Views())
            {
                QuestId id = view.Quest.Id;
                if (_published.TryGetValue(id, out QuestView? last) && ReferenceEquals(last, view))
                {
                    continue;
                }

                _published[id] = view;
                foreach (Delegate handler in handlers)
                {
                    notify(() => ((Action<QuestView>)handler)(view));
                }
            }
        }

        public QuestsState Capture() => new QuestsState
        {
            version = QuestsState.CurrentVersion,
            tracked = Tracked?.Value ?? "",
            order = _order,
            quests = _entries.Values
                .OrderBy(static entry => entry.Order)
                .Select(static entry => new QuestState
                {
                    id = entry.Quest.Id.Value,
                    status = entry.Status.ToString(),
                    step = entry.Step < entry.Quest.Steps.Count ? entry.Quest.Steps[entry.Step].Id : "",
                    goals = entry.Status == QuestStatus.Active ? entry.Saved.ToList() : new List<long>(),
                    completed = entry.Completed,
                    isNew = entry.IsNew,
                    order = entry.Order,
                })
                .Concat(_strays.Select(Copy))
                .ToList(),
        };

        private static QuestState Copy(QuestState state) => new QuestState
        {
            id = state.id,
            status = state.status,
            step = state.step,
            goals = (state.goals ?? new List<long>()).ToList(),
            completed = state.completed,
            isNew = state.isNew,
            order = state.order,
        };

        private List<Entry> Active() => _entries.Values
            .Where(static entry => entry.Status == QuestStatus.Active)
            .OrderBy(static entry => entry.Order)
            .ToList();

        private void Open(Quest quest, QuestStatus status)
        {
            if (!_entries.TryGetValue(quest.Id, out Entry? entry))
            {
                entry = new Entry(quest);
                _entries.Add(quest.Id, entry);
            }

            entry.Status = status;
            entry.IsNew = true;
            entry.Order = ++_order;
            entry.StartStep(0);
        }

        // Reads an active quest's goals, says what changed, and completes its step when enough are met.
        private bool Settle(Entry entry)
        {
            Quest quest = entry.Quest;
            QuestStep step = quest.Steps[entry.Step];
            GoalReading[] now = step.Goals.Select((goal, i) => goal.Read(entry.Saved[i], _facts)).ToArray();
            GoalReading[]? before = entry.Readings;
            if (before is null || !before.SequenceEqual(now))
            {
                entry.Readings = now;
                entry.Touch();
                for (int i = 0; i < now.Length; i++)
                {
                    // A step that starts with nothing done yet has no progress to tell.
                    if (!now[i].Equals(before?[i] ?? default))
                    {
                        _facts.Record(new GoalProgressed(quest, step, i, now[i]));
                    }
                }
            }

            if (now.Count(static reading => reading.Met) < step.Needed)
            {
                return false;
            }

            if (entry.Step + 1 < quest.Steps.Count)
            {
                _facts.Record(new StepCompleted(quest, step));
                entry.StartStep(entry.Step + 1);
                entry.IsNew = true;
            }
            else
            {
                Complete(entry, step);
            }

            return true;
        }

        private void Complete(Entry entry, QuestStep lastStep)
        {
            Quest quest = entry.Quest;
            entry.Completed++;
            Quest? next;
            try
            {
                // The branches can ask about this very quest, so it already counts as completed.
                next = quest.Next.FirstOrDefault(branch => branch.When?.IsMet(_facts) != false) is { } branch
                    ? _catalog.Find(branch.Quest)
                    : null;
            }
            catch
            {
                entry.Completed--;
                throw;
            }

            entry.Status = quest.RewardTiming == RewardTiming.OnClaim ? QuestStatus.ReadyToClaim : QuestStatus.Completed;
            entry.Order = ++_order;
            entry.StartStep(quest.Steps.Count);
            if (next != null && !IsFresh(next) && _entries[next.Id].Status != QuestStatus.Offered)
            {
                next = null;
            }

            _facts.Record(new StepCompleted(quest, lastStep));
            object? receipt = entry.Status == QuestStatus.Completed ? Give(quest) : null;
            var completed = new QuestCompleted(quest, receipt, next?.Id);
            _facts.Record(completed);
            _facts.Announce(completed, QuestJournal.CompletedTally(), QuestJournal.CompletedTally(quest.Category));
            if (next != null)
            {
                Accept(next);
            }

            if (Tracked == quest.Id)
            {
                Track(next?.Id);
            }
        }

        private object? Give(Quest quest)
        {
            try
            {
                return quest.Reward is null ? null : _rewards!.Give(quest.Reward);
            }
            catch (Exception e)
            {
                _facts.Defer(e);
                return null;
            }
        }

        private void Load(QuestsState saved)
        {
            SavedState.CheckVersion(saved.version, QuestsState.CurrentVersion);
            _order = saved.order;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (QuestState state in saved.quests ?? new List<QuestState>())
            {
                string id = Names.Require(state?.id, nameof(saved));
                if (!seen.Add(id)
                    || state!.completed < 0
                    || !Enum.TryParse(state.status, out QuestStatus status)
                    || !Enum.IsDefined(typeof(QuestStatus), status)
                    || status == QuestStatus.Unknown)
                {
                    throw new ArgumentException($"The saved quest {id} is damaged or listed twice.", nameof(saved));
                }

                _order = Math.Max(_order, state.order);
                if (_catalog.Find(id) is not { } quest)
                {
                    _strays.Add(Copy(state));
                    _loadProblems.Add(new Problem(id, "The save has this quest, but the game doesn't."));
                    continue;
                }

                var entry = new Entry(quest)
                {
                    Status = status,
                    Completed = state.completed,
                    IsNew = state.isNew,
                    Order = state.order,
                };
                int step = StepOf(quest, state.step);
                entry.StartStep(
                    status is QuestStatus.Completed or QuestStatus.ReadyToClaim ? quest.Steps.Count : Math.Max(step, 0));
                if (status == QuestStatus.Active)
                {
                    if (step < 0)
                    {
                        _loadProblems.Add(new Problem(id, $"The saved step \"{state.step}\" is gone, so it starts over."));
                    }
                    else
                    {
                        Restore(entry, state);
                    }
                }

                _entries.Add(quest.Id, entry);
            }

            if (!string.IsNullOrEmpty(saved.tracked)
                && _entries.TryGetValue(saved.tracked, out Entry? tracked)
                && tracked.Status == QuestStatus.Active)
            {
                Tracked = tracked.Quest.Id;
            }
        }

        private static int StepOf(Quest quest, string? id)
        {
            for (int i = 0; i < quest.Steps.Count; i++)
            {
                if (quest.Steps[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Restore(Entry entry, QuestState state)
        {
            List<long> goals = state.goals ?? new List<long>();
            for (int i = 0; i < Math.Min(goals.Count, entry.Saved.Length); i++)
            {
                entry.Saved[i] = goals[i];
            }

            if (goals.Count != entry.Saved.Length)
            {
                _loadProblems.Add(new Problem(
                    state.id,
                    $"The step \"{state.step}\" had {goals.Count} goals and now has {entry.Saved.Length}."));
            }
        }

        private sealed class Entry
        {
            private QuestView? _view;

            public Entry(Quest quest) => Quest = quest;

            public Quest Quest { get; }

            public QuestStatus Status { get; set; }

            /// <summary>The current step's place; the number of steps once completed.</summary>
            public int Step { get; private set; }

            public long[] Saved { get; private set; } = Array.Empty<long>();

            /// <summary>What the goals read last; null when the step hasn't been read yet.</summary>
            public GoalReading[]? Readings { get; set; }

            public int Completed { get; set; }

            public bool IsNew { get; set; }

            public long Order { get; set; }

            public QuestView View => _view ??= Look();

            /// <summary>It reads differently now.</summary>
            public void Touch() => _view = null;

            public void StartStep(int step)
            {
                Step = step;
                Saved = new long[step < Quest.Steps.Count ? Quest.Steps[step].Goals.Count : 0];
                Readings = null;
                Touch();
            }

            private QuestView Look()
            {
                bool open = Status is QuestStatus.Offered or QuestStatus.Active;
                return new QuestView(
                    Quest,
                    Status,
                    Step < Quest.Steps.Count ? Quest.Steps[Step] : null,
                    open ? Array.AsReadOnly(Readings ?? new GoalReading[Saved.Length]) : null,
                    Completed,
                    IsNew,
                    Order);
            }
        }
    }
}
