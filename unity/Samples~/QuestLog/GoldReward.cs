using System;
using BrunoCPF.Waymark.Authoring;
using UnityEngine;

namespace BrunoCPF.Waymark.Samples.QuestLog
{
    /// <summary>What the game gives. <see cref="QuestLogSample.Give"/> receives it.</summary>
    public sealed class Gold
    {
        public Gold(int amount) => Amount = amount;

        public int Amount { get; }
    }

    /// <summary>The same, as a choice in the Inspector's reward menu.</summary>
    [Serializable]
    [NodeName("Gold")]
    public sealed class GoldReward : RewardNode
    {
        [SerializeField, Min(1)] private int _amount = 10;

        public override object Build() => new Gold(_amount);
    }
}
