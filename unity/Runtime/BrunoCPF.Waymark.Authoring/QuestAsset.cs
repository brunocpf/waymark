using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>
    /// A quest edited in the Inspector. Derive from it to add fields of the game's own (a giver, texts, a map marker): the
    /// built quest's <see cref="Quest.Data"/> is this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Waymark/Quest", fileName = "Quest", order = 0)]
    public class QuestAsset : ScriptableObject
    {
        [Tooltip("Unique among the quests. Saves keep it, so don't change it once the game ships.")]
        [SerializeField] private string _id = "";
        [Tooltip("The game's own grouping, such as \"main\" or \"side\".")]
        [SerializeField] private string _category = "";
        [SerializeField] private List<Step> _steps = new List<Step> { new Step() };
        [SerializeReference] private RewardNode? _reward;
        [SerializeField] private RewardTiming _rewardTiming = RewardTiming.OnCompletion;
        [Tooltip("Accepted when this completes: the first one whose condition holds, or that has none.")]
        [SerializeField] private List<Branch> _next = new List<Branch>();
        [Tooltip("What must hold for it to be offered or accepted. Empty for nothing.")]
        [SerializeReference] private ConditionNode? _offeredWhen;
        [Tooltip("Ends it unfinished, without its reward. Empty for never.")]
        [SerializeReference] private ConditionNode? _closedWhen;
        [Tooltip("Can be offered again once completed or failed.")]
        [SerializeField] private bool _repeatable;

        public string Id => _id;

        public string Category => _category;

        /// <exception cref="ArgumentException">It has problems; the message lists them all.</exception>
        public Quest Build() => AssetBuild.Finish(Build(out IReadOnlyList<Problem> problems), problems);

        /// <summary>The quest, or null with every problem that keeps it from being built.</summary>
        public Quest? Build(out IReadOnlyList<Problem> problems)
        {
            var build = new AssetBuild(name);
            if (string.IsNullOrWhiteSpace(_id))
            {
                build.Add("Id", "Give it an id.");
            }

            List<QuestStep> steps = build.Each("Step", _steps, (where, step) => step.Build(build, where));
            object? reward = build.Try("Reward", _reward);
            List<NextQuest> next = build.Each("Next", _next, (where, branch) => branch.Build(build, where));
            Condition? offeredWhen = build.Try("Offered When", _offeredWhen);
            Condition? closedWhen = build.Try("Closed When", _closedWhen);
            Quest? quest = build.Problems.Count > 0 ? null : build.Try("", () => new Quest(
                _id, steps, _category, reward, _rewardTiming, next, offeredWhen, closedWhen, _repeatable, data: this));
            problems = build.Problems.AsReadOnly();
            return quest;
        }

        [Serializable]
        private sealed class Step
        {
            [Tooltip("Unique in the quest. Saves keep it, so don't change it once the game ships.")]
            [SerializeField] private string _id = "";
            [Tooltip("Once the game ships, add new goals at the end: progress is saved in this order.")]
            [SerializeReference] private List<GoalNode?> _goals = new List<GoalNode?>();
            [Tooltip("How many goals complete the step; 0 for all.")]
            [SerializeField, Min(0)] private int _needed;

            public QuestStep? Build(AssetBuild build, string where)
            {
                int before = build.Problems.Count;
                if (string.IsNullOrWhiteSpace(_id))
                {
                    build.Add(where, "Give it an id.");
                }

                List<Goal> goals = build.Each(where + ", Goal", _goals, (at, goal) =>
                    build.Try(at, () => goal is null ? throw new ArgumentException("Choose the goal.") : goal.Build()));
                return build.Problems.Count > before
                    ? null
                    : build.Try(where, () => new QuestStep(_id, goals, _needed == 0 ? (int?)null : _needed));
            }
        }

        [Serializable]
        private sealed class Branch
        {
            [SerializeField] private QuestAsset? _quest;
            [Tooltip("Empty for always, which suits the last one.")]
            [SerializeReference] private ConditionNode? _when;

            public NextQuest? Build(AssetBuild build, string where)
            {
                Condition? when = build.Try(where, _when);
                return build.Try(where, () => new NextQuest(
                    _quest == null ? throw new ArgumentException("Choose the quest.")
                    : string.IsNullOrWhiteSpace(_quest.Id) ? throw new ArgumentException($"{_quest.name} has no id.")
                    : _quest.Id,
                    when));
            }
        }
    }
}
