using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Authoring;
using UnityEngine;

namespace BrunoCPF.Waymark.Samples.QuestLog
{
    /// <summary>
    /// A quest with this game's own fields: what the log says about it. The log finds them again through
    /// <c>quest.Data</c>, which is this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Waymark Samples/Story Quest", fileName = "Quest")]
    public sealed class StoryQuestAsset : QuestAsset
    {
        [Header("What the log says")]
        [SerializeField] private string _title = "";
        [Tooltip("One for each step, in the same order.")]
        [SerializeField] private List<StepText> _texts = new List<StepText>();

        public string Title => _title;

        public StepText TextOf(int step) => _texts[step];

        [Serializable]
        public sealed class StepText
        {
            [SerializeField, TextArea(2, 4)] private string _story = "";
            [Tooltip("One for each goal, in the same order.")]
            [SerializeField] private List<string> _goals = new List<string>();

            public string Story => _story;

            public string Goal(int index) => _goals[index];
        }
    }
}
