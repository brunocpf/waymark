using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Milestones;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>
    /// A milestone edited in the Inspector. Derive from it to add fields of the game's own (a category, an icon): the built
    /// milestone's <see cref="Milestone.Data"/> is this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Waymark/Milestone", fileName = "Milestone", order = 1)]
    public class MilestoneAsset : ScriptableObject
    {
        [Tooltip("Unique among the milestones. Saves keep it, so don't change it once the game ships.")]
        [SerializeField] private string _id = "";
        [Tooltip("What it follows.")]
        [SerializeReference] private MeasureNode? _number;
        [Tooltip("Each tier asks more than the last.")]
        [SerializeField] private List<Tier> _tiers = new List<Tier> { new Tier() };
        [SerializeField] private RewardTiming _rewardTiming = RewardTiming.OnClaim;
        [Tooltip("What shows before it's revealed.")]
        [SerializeField] private MilestoneVisibility _visibility = MilestoneVisibility.Open;
        [Tooltip("What reveals a hidden or teased milestone. Leave it empty for an open one.")]
        [SerializeReference] private ConditionNode? _revealedWhen;

        public string Id => _id;

        /// <exception cref="ArgumentException">It has problems; the message lists them all.</exception>
        public Milestone Build() => AssetBuild.Finish(Build(out IReadOnlyList<Problem> problems), problems);

        /// <summary>The milestone, or null with every problem that keeps it from being built.</summary>
        public Milestone? Build(out IReadOnlyList<Problem> problems)
        {
            var build = new AssetBuild(name);
            if (string.IsNullOrWhiteSpace(_id))
            {
                build.Add("Id", "Give it an id.");
            }

            Measure? number = build.Try("Number", () =>
                _number is null ? throw new ArgumentException("Choose the number.") : _number.Build());
            List<MilestoneTier> tiers = build.Each("Tier", _tiers, (where, tier) => tier.Build(build, where));
            Condition? revealedWhen = build.Try("Revealed When", _revealedWhen);
            Milestone? milestone = build.Problems.Count > 0 ? null : build.Try("", () => new Milestone(
                _id, number!, tiers, _visibility, revealedWhen, _rewardTiming, data: this));
            problems = build.Problems.AsReadOnly();
            return milestone;
        }

        [Serializable]
        private sealed class Tier
        {
            [SerializeField, Min(1)] private long _target = 1;
            [SerializeReference] private RewardNode? _reward;

            public MilestoneTier? Build(AssetBuild build, string where)
            {
                object? reward = build.Try(where + ", Reward", _reward);
                return build.Try(where, () => new MilestoneTier(_target, reward));
            }
        }
    }
}
