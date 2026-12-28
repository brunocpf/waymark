using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    /// <summary>
    /// The game's quests, and the ones a new game starts with. Derive from it to check more, with <see cref="Rules"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Waymark/Quest Set", fileName = "Quests", order = 3)]
    public class QuestSetAsset : ScriptableObject, IRuleSet
    {
        [SerializeField] private List<QuestAsset?> _quests = new List<QuestAsset?>();
        [Tooltip("Accepted when a new game begins.")]
        [SerializeField] private List<QuestAsset?> _start = new List<QuestAsset?>();

        /// <summary>For <see cref="QuestJournal"/>'s start.</summary>
        public IEnumerable<QuestId> Start => _start.Where(static quest => quest != null).Select(static quest => new QuestId(quest!.Id));

        /// <summary>Checks beyond each quest's own, such as <see cref="QuestRules.Storyline"/>.</summary>
        protected virtual ICatalogRule[] Rules => Array.Empty<ICatalogRule>();

        /// <summary>The quests, for <see cref="QuestJournal"/>.</summary>
        /// <exception cref="ArgumentException">There are problems; the message lists them all.</exception>
        public QuestCatalog Build() =>
            new QuestCatalog(AssetBuild.Finish(Build(out IReadOnlyList<Problem> problems), problems), Rules);

        public IReadOnlyList<Problem> Check()
        {
            _ = Build(out IReadOnlyList<Problem> problems);
            return problems;
        }

        private List<Quest> Build(out IReadOnlyList<Problem> problems)
        {
            var build = new AssetBuild(name);
            List<Quest> quests = build.Each("Quest", _quests, (where, asset) =>
            {
                if (asset == null)
                {
                    build.Add(where, "Choose the quest.");
                    return null;
                }

                Quest? quest = asset.Build(out IReadOnlyList<Problem> own);
                build.Problems.AddRange(own);
                return quest;
            });
            for (int i = 0; i < _start.Count; i++)
            {
                if (_start[i] == null || !_quests.Contains(_start[i]))
                {
                    build.Add($"Start {i + 1}", "Choose one of the quests above.");
                }
            }

            // With one missing, everything that leads to it would look wrong too.
            problems = build.Problems.Count > 0 ? build.Problems.AsReadOnly() : QuestCatalog.Check(quests, Rules);
            return quests;
        }
    }
}
