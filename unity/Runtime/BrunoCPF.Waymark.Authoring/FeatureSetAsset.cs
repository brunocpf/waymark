using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Unlocks;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>The game's features and what unlocks them, edited in one place.</summary>
    [CreateAssetMenu(menuName = "Waymark/Feature Set", fileName = "Features", order = 2)]
    public class FeatureSetAsset : ScriptableObject, IRuleSet
    {
        [Tooltip("In the order their unlocks are announced.")]
        [SerializeField] private List<Entry> _features = new List<Entry>();

        /// <summary>The features, for <see cref="FeatureUnlocks"/>.</summary>
        /// <exception cref="ArgumentException">There are problems; the message lists them all.</exception>
        public IReadOnlyList<Feature> Build() => AssetBuild.Finish(Build(out IReadOnlyList<Problem> problems), problems);

        public IReadOnlyList<Problem> Check()
        {
            _ = Build(out IReadOnlyList<Problem> problems);
            return problems;
        }

        private IReadOnlyList<Feature> Build(out IReadOnlyList<Problem> problems)
        {
            var build = new AssetBuild(name);
            List<Feature> features = build.Each("Feature", _features, (where, entry) => entry.Build(build, where));

            // With one missing, everything that requires it would look wrong too.
            problems = build.Problems.Count > 0 ? build.Problems.AsReadOnly() : FeatureUnlocks.Check(features);
            return features.AsReadOnly();
        }

        [Serializable]
        private sealed class Entry
        {
            [Tooltip("Unique among the features. Saves keep it, so don't change it once the game ships.")]
            [SerializeField] private string _id = "";
            [Tooltip("Empty when it only needs the features below.")]
            [SerializeReference] private ConditionNode? _unlockedBy;
            [Tooltip("Ids of the features it can't do without.")]
            [SerializeField] private List<string> _requires = new List<string>();
            [Tooltip("When it's known but unusable, and why. The first that applies wins.")]
            [SerializeField] private List<Limit> _disabledBy = new List<Limit>();
            [Tooltip("Off to lock it again when its condition stops holding.")]
            [SerializeField] private bool _staysUnlocked = true;

            public Feature? Build(AssetBuild build, string where)
            {
                int before = build.Problems.Count;
                if (string.IsNullOrWhiteSpace(_id))
                {
                    build.Add(where, "Give it an id.");
                }
                else
                {
                    where = _id;
                }

                Condition? unlockedBy = build.Try(where + ", Unlocked By", _unlockedBy);
                List<Restriction> disabledBy = build.Each(where + ", Disabled By", _disabledBy, (at, limit) => limit.Build(build, at));
                if (_requires.Any(string.IsNullOrWhiteSpace))
                {
                    build.Add(where, "A feature it requires has no id.");
                }

                return build.Problems.Count > before
                    ? null
                    : build.Try(where, () => new Feature(
                        _id, unlockedBy, _requires.Select(static id => new FeatureId(id)), disabledBy, _staysUnlocked));
            }
        }

        [Serializable]
        private sealed class Limit
        {
            [SerializeReference] private ConditionNode? _when;
            [Tooltip("For the UI: a text key, or text.")]
            [SerializeField] private string _reason = "";

            public Restriction? Build(AssetBuild build, string where) => build.Try(where, () => new Restriction(
                _when is null ? throw new ArgumentException("Choose the condition.") : _when.Build(),
                string.IsNullOrWhiteSpace(_reason) ? throw new ArgumentException("Give a reason.") : _reason));
        }
    }
}
