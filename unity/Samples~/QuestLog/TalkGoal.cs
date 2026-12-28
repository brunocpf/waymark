using System;
using BrunoCPF.Waymark.Authoring;
using BrunoCPF.Waymark.Quests;
using UnityEngine;

namespace BrunoCPF.Waymark.Samples.QuestLog
{
    /// <summary>A goal of the game's own. Writing this class is all it takes to add it to the Inspector's menu.</summary>
    [Serializable]
    [NodeName("Talk to")]
    public sealed class TalkGoal : GoalNode
    {
        [SerializeField] private string _who = "";

        public override Goal Build()
        {
            string who = _who;
            return Goal.Once<Talked>(talk => talk.Who == who);
        }
    }
}
