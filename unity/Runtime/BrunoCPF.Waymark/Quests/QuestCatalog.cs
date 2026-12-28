using System;
using System.Collections.Generic;
using System.Linq;

namespace BrunoCPF.Waymark.Quests
{
    /// <summary>All the quests, checked as a whole.</summary>
    public sealed class QuestCatalog
    {
        private readonly Dictionary<QuestId, Quest> _byId;

        /// <exception cref="ArgumentException">Any problem <see cref="Check"/> finds.</exception>
        public QuestCatalog(IEnumerable<Quest> quests, params ICatalogRule[] rules)
        {
            Quests = (quests ?? throw new ArgumentNullException(nameof(quests))).ToList().AsReadOnly();
            IReadOnlyList<Problem> problems = Check(Quests, rules);
            if (problems.Count > 0)
            {
                throw new ArgumentException(string.Join("\n", problems), nameof(quests));
            }

            _byId = Quests.ToDictionary(static quest => quest.Id);
        }

        public IReadOnlyList<Quest> Quests { get; }

        /// <summary>The quest with an id; null when there's none.</summary>
        public Quest? Find(QuestId id) => _byId.TryGetValue(id, out Quest? quest) ? quest : null;

        /// <summary>
        /// Every problem with a set of quests, for editor tools and builds; empty when it's sound. A quest named inside
        /// a game's own condition, measure or goal can't be seen here.
        /// </summary>
        public static IReadOnlyList<Problem> Check(IEnumerable<Quest> quests, params ICatalogRule[] rules)
        {
            IReadOnlyList<Quest> all = (quests ?? throw new ArgumentNullException(nameof(quests))).ToList().AsReadOnly();
            _ = rules ?? throw new ArgumentNullException(nameof(rules));
            if (all.Contains(null!) || Array.IndexOf(rules, null!) >= 0)
            {
                throw new ArgumentException("A quest or a rule is null.", nameof(quests));
            }

            var problems = new List<Problem>();
            var ids = new HashSet<QuestId>();
            foreach (Quest quest in all.Where(quest => !ids.Add(quest.Id)))
            {
                problems.Add(new Problem(quest.Id.Value, "Two quests have this id."));
            }

            foreach (Quest quest in all)
            {
                foreach (NextQuest next in quest.Next.Where(next => !ids.Contains(next.Quest)))
                {
                    problems.Add(new Problem(quest.Id.Value, $"It leads to {next.Quest}, which doesn't exist."));
                }

                IEnumerable<Condition?> conditions = quest.Next.Select(static next => next.When)
                    .Concat(quest.Steps.SelectMany(static step => step.Goals).Select(static goal => goal.Source))
                    .Append(quest.OfferedWhen)
                    .Append(quest.ClosedWhen);
                foreach (QuestId named in conditions.SelectMany(Named).Distinct().Where(id => !ids.Contains(id)))
                {
                    problems.Add(new Problem(quest.Id.Value, $"It waits for {named}, which doesn't exist."));
                }
            }

            // The rules can count on ids that are unique and lead somewhere.
            if (problems.Count == 0)
            {
                problems.AddRange(rules.SelectMany(rule => rule.Check(all)));
            }

            return problems.AsReadOnly();
        }

        private static IEnumerable<QuestId> Named(Condition? condition) =>
            condition is null ? Enumerable.Empty<QuestId>()
            : condition is QuestCompletedCondition completed ? new[] { completed.Quest }
            : condition.Parts.SelectMany(Named);
    }

    /// <summary>A check of the game's own on its quests.</summary>
    public interface ICatalogRule
    {
        /// <param name="quests">The quests. Their ids are unique, and every quest they lead to exists.</param>
        /// <returns>What's wrong; empty for nothing.</returns>
        IEnumerable<Problem> Check(IReadOnlyList<Quest> quests);
    }

    /// <summary>Whether the player may accept a quest, beyond the quest's own conditions.</summary>
    public interface IQuestPolicy
    {
        bool CanAccept(Quest quest, QuestJournal journal);
    }

    /// <summary>Ready-made rules.</summary>
    public static class QuestRules
    {
        /// <summary>At most this many quests of a category active at a time.</summary>
        public static IQuestPolicy MaxActive(string category, int count) => new MaxActivePolicy(
            category ?? throw new ArgumentNullException(nameof(category)),
            count < 1 ? throw new ArgumentOutOfRangeException(nameof(count), count, "Allow at least one.") : count);

        /// <summary>
        /// A category is one story: it starts at one quest, leads only to its own quests, never loops, and can reach
        /// every one of them.
        /// </summary>
        public static ICatalogRule Storyline(string category, QuestId first)
        {
            _ = Names.Require(first.Value, nameof(first));
            return new StorylineRule(category ?? throw new ArgumentNullException(nameof(category)), first);
        }

        private sealed class MaxActivePolicy : IQuestPolicy
        {
            private readonly string _category;
            private readonly int _count;

            public MaxActivePolicy(string category, int count)
            {
                _category = category;
                _count = count;
            }

            public bool CanAccept(Quest quest, QuestJournal journal) =>
                quest.Category != _category
                || journal.All.Count(view => view.Status == QuestStatus.Active && view.Quest.Category == _category) < _count;
        }

        private sealed class StorylineRule : ICatalogRule
        {
            private readonly string _category;
            private readonly QuestId _first;

            public StorylineRule(string category, QuestId first)
            {
                _category = category;
                _first = first;
            }

            public IEnumerable<Problem> Check(IReadOnlyList<Quest> quests)
            {
                Dictionary<QuestId, Quest> story =
                    quests.Where(quest => quest.Category == _category).ToDictionary(static quest => quest.Id);
                var problems = new List<Problem>();
                if (!story.ContainsKey(_first))
                {
                    problems.Add(new Problem(_first.Value, $"The \"{_category}\" story starts here, but has no such quest."));
                    return problems;
                }

                var done = new HashSet<QuestId>();
                var path = new HashSet<QuestId>();
                Visit(_first);
                foreach (Quest quest in story.Values.Where(quest => !done.Contains(quest.Id)))
                {
                    problems.Add(new Problem(quest.Id.Value, $"Nothing leads here from {_first}."));
                }

                return problems;

                void Visit(QuestId id)
                {
                    if (done.Contains(id))
                    {
                        return;
                    }

                    _ = path.Add(id);
                    foreach (QuestId next in story[id].Next.Select(static next => next.Quest).Distinct())
                    {
                        if (!story.ContainsKey(next))
                        {
                            problems.Add(new Problem(id.Value, $"It leads to {next}, outside the \"{_category}\" story."));
                        }
                        else if (path.Contains(next))
                        {
                            problems.Add(new Problem(id.Value, $"It leads back to {next}."));
                        }
                        else
                        {
                            Visit(next);
                        }
                    }

                    _ = path.Remove(id);
                    _ = done.Add(id);
                }
            }
        }
    }
}
