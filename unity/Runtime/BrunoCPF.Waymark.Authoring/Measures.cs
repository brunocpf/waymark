using System;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    [Serializable]
    [NodeName("Running total")]
    public sealed class TotalMeasure : MeasureNode
    {
        [Tooltip("A total from the game's TallyRules, counted since the game started.")]
        [SerializeField] private string _total = "";

        public override Measure Build() =>
            string.IsNullOrWhiteSpace(_total) ? throw new ArgumentException("Name the total.") : Measure.Total(_total);
    }

    [Serializable]
    [NodeName("Quests completed")]
    public sealed class QuestsCompletedMeasure : MeasureNode
    {
        [Tooltip("Empty for every category.")]
        [SerializeField] private string _category = "";

        public override Measure Build() =>
            Measure.Total(QuestJournal.CompletedTally(string.IsNullOrWhiteSpace(_category) ? null : _category));
    }

    [Serializable]
    [NodeName("Condition holds")]
    public sealed class ConditionMeasure : MeasureNode
    {
        [SerializeReference] private ConditionNode? _condition;

        public override Measure Build() => Measure.Met(Require(_condition, "condition").Build());
    }
}
