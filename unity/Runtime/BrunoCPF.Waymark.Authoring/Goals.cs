using System;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    [Serializable]
    [NodeName("Count")]
    public sealed class CountGoal : GoalNode
    {
        [Tooltip("A total from the game's TallyRules. Only what's added after the step starts counts.")]
        [SerializeField] private string _total = "";
        [SerializeField, Min(1)] private long _target = 1;

        public override Goal Build() =>
            string.IsNullOrWhiteSpace(_total) ? throw new ArgumentException("Name the total.") : Goal.Count(_total, _target);
    }

    [Serializable]
    [NodeName("Reach a number")]
    public sealed class ReachGoal : GoalNode
    {
        [SerializeReference] private MeasureNode? _number;
        [SerializeField, Min(1)] private long _target = 1;

        public override Goal Build() => Goal.Reach(Require(_number, "number").Build(), _target);
    }

    [Serializable]
    [NodeName("Meet a condition")]
    public sealed class ConditionGoal : GoalNode
    {
        [SerializeReference] private ConditionNode? _condition;

        public override Goal Build() => Goal.Met(Require(_condition, "condition").Build());
    }
}
