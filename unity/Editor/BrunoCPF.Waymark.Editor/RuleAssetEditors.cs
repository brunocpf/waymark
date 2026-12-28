using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Authoring;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace BrunoCPF.Waymark.Editor
{
    /// <summary>The usual fields, with the asset's problems above them as they're fixed.</summary>
    internal abstract class RuleAssetEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var problems = new HelpBox("", HelpBoxMessageType.Warning) { name = "problems" };
            root.Add(problems);
            var fields = new VisualElement();
            InspectorElement.FillDefaultInspector(fields, serializedObject, this);
            root.Add(fields);
            Show();
            root.TrackSerializedObjectValue(serializedObject, _ => Show());
            return root;

            void Show()
            {
                IReadOnlyList<Problem> found = targets.Length == 1 ? Check() : new List<Problem>();
                problems.style.display = found.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

                // The asset's own name says nothing here; another asset's does.
                problems.text = string.Join("\n", found.Select(problem =>
                    problem.Owner == target.name ? problem.Message : problem.ToString()));
            }
        }

        protected abstract IReadOnlyList<Problem> Check();
    }

    [CustomEditor(typeof(QuestAsset), true)]
    [CanEditMultipleObjects]
    internal sealed class QuestAssetEditor : RuleAssetEditor
    {
        protected override IReadOnlyList<Problem> Check()
        {
            _ = ((QuestAsset)target).Build(out IReadOnlyList<Problem> problems);
            return problems;
        }
    }

    [CustomEditor(typeof(MilestoneAsset), true)]
    [CanEditMultipleObjects]
    internal sealed class MilestoneAssetEditor : RuleAssetEditor
    {
        protected override IReadOnlyList<Problem> Check()
        {
            _ = ((MilestoneAsset)target).Build(out IReadOnlyList<Problem> problems);
            return problems;
        }
    }

    [CustomEditor(typeof(FeatureSetAsset), true)]
    internal sealed class FeatureSetAssetEditor : RuleAssetEditor
    {
        protected override IReadOnlyList<Problem> Check() => ((IRuleSet)target).Check();
    }

    [CustomEditor(typeof(QuestSetAsset), true)]
    internal sealed class QuestSetAssetEditor : RuleAssetEditor
    {
        protected override IReadOnlyList<Problem> Check() => ((IRuleSet)target).Check();
    }

    [CustomEditor(typeof(MilestoneSetAsset), true)]
    internal sealed class MilestoneSetAssetEditor : RuleAssetEditor
    {
        protected override IReadOnlyList<Problem> Check() => ((IRuleSet)target).Check();
    }
}
