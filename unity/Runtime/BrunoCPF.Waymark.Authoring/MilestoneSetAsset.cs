using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Milestones;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>The game's milestones.</summary>
    [CreateAssetMenu(menuName = "Waymark/Milestone Set", fileName = "Milestones", order = 4)]
    public class MilestoneSetAsset : ScriptableObject, IRuleSet
    {
        [Tooltip("In the order the UI lists them.")]
        [SerializeField] private List<MilestoneAsset?> _milestones = new List<MilestoneAsset?>();

        /// <summary>The milestones, for <see cref="MilestoneBoard"/>.</summary>
        /// <exception cref="ArgumentException">There are problems; the message lists them all.</exception>
        public IReadOnlyList<Milestone> Build() => AssetBuild.Finish(Build(out IReadOnlyList<Problem> problems), problems);

        public IReadOnlyList<Problem> Check()
        {
            _ = Build(out IReadOnlyList<Problem> problems);
            return problems;
        }

        private IReadOnlyList<Milestone> Build(out IReadOnlyList<Problem> problems)
        {
            var build = new AssetBuild(name);
            List<Milestone> milestones = build.Each("Milestone", _milestones, (where, asset) =>
            {
                if (asset == null)
                {
                    build.Add(where, "Choose the milestone.");
                    return null;
                }

                Milestone? milestone = asset.Build(out IReadOnlyList<Problem> own);
                build.Problems.AddRange(own);
                return milestone;
            });
            problems = build.Problems.Count > 0 ? build.Problems.AsReadOnly() : MilestoneBoard.Check(milestones);
            return milestones.AsReadOnly();
        }
    }
}
