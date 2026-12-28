using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Authoring
{
    [Serializable]
    [NodeName("Flag is set")]
    public sealed class FlagCondition : ConditionNode
    {
        [SerializeField] private string _flag = "";

        public override Condition Build() =>
            string.IsNullOrWhiteSpace(_flag) ? throw new ArgumentException("Name the flag.") : new Flag(_flag);
    }

    [Serializable]
    [NodeName("Quest is completed")]
    public sealed class QuestCompletedCondition : ConditionNode
    {
        [SerializeField] private QuestAsset? _quest;

        public override Condition Build() => QuestJournal.Completed(Require(_quest, "quest").Id);
    }

    [Serializable]
    [NodeName("Number is at least")]
    public sealed class AtLeastCondition : ConditionNode
    {
        [SerializeReference] private MeasureNode? _number;
        [SerializeField] private long _value = 1;

        public override Condition Build() => Condition.AtLeast(Require(_number, "number").Build(), _value);
    }

    [Serializable]
    [NodeName("All of")]
    public sealed class AllCondition : ConditionNode
    {
        [SerializeReference] private List<ConditionNode?> _conditions = new List<ConditionNode?>();

        public override Condition Build() =>
            Condition.All(_conditions.Select(static node => Require(node, "condition").Build()).ToArray());
    }

    [Serializable]
    [NodeName("Any of")]
    public sealed class AnyCondition : ConditionNode
    {
        [SerializeReference] private List<ConditionNode?> _conditions = new List<ConditionNode?>();

        public override Condition Build() =>
            Condition.Any(_conditions.Select(static node => Require(node, "condition").Build()).ToArray());
    }

    [Serializable]
    [NodeName("Not")]
    public sealed class NotCondition : ConditionNode
    {
        [SerializeReference] private ConditionNode? _condition;

        public override Condition Build() => Condition.Not(Require(_condition, "condition").Build());
    }
}
