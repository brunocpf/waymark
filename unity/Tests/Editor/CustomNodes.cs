using System;
using BrunoCPF.Waymark.Authoring;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Editor.Tests
{
    /// <summary>A goal, a reward and nothing else, as a game would add them.</summary>
    [Serializable]
    [NodeName("Test/Hear a word")]
    internal sealed class HearGoal : GoalNode
    {
        [SerializeField] private string _word = "hello";

        public override Goal Build()
        {
            string word = _word;
            return Goal.Once<string>(heard => heard == word);
        }
    }

    [Serializable]
    internal sealed class CoinsReward : RewardNode
    {
        [SerializeField] private int _amount = 5;

        public override object Build() => _amount > 0 ? _amount : throw new ArgumentException("Give some coins.");
    }

    /// <summary>Not serializable, so Unity couldn't keep it and the menu must not offer it.</summary>
    internal sealed class ForgottenGoal : GoalNode
    {
        public override Goal Build() => throw new NotSupportedException();
    }
}
