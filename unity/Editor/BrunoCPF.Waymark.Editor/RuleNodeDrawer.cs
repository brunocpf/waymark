using System;
using System.Collections.Generic;
using BrunoCPF.Waymark.Authoring;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace BrunoCPF.Waymark.Editor
{
    /// <summary>A menu of the kinds a rule can be, above the chosen kind's own fields.</summary>
    [CustomPropertyDrawer(typeof(RuleNode), true)]
    internal sealed class RuleNodeDrawer : PropertyDrawer
    {
        private const string None = "None";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            _ = RuleNodes.Unshare(property.serializedObject);
            SerializedProperty node = property.Copy();
            List<Type> kinds = RuleNodes.KindsFor(node);
            var names = new List<string> { None };
            foreach (Type kind in kinds)
            {
                string name = RuleNodes.NameOf(kind);
                names.Add(names.Contains(name) ? $"{name} ({kind.FullName})" : name);
            }

            var root = new VisualElement();
            var picker = new DropdownField(RuleNodes.LabelOf(node), names, 0) { tooltip = node.tooltip };
            picker.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            var fields = new VisualElement();
            fields.style.marginLeft = 15;
            root.Add(picker);
            root.Add(fields);

            long shown = 0;
            Show();
            picker.RegisterValueChangedCallback(change =>
            {
                int index = names.IndexOf(change.newValue);
                node.serializedObject.Update();
                node.managedReferenceValue = index <= 0 ? null : Activator.CreateInstance(kinds[index - 1]);
                _ = node.serializedObject.ApplyModifiedProperties();
                Show();
                change.StopPropagation();
            });

            // Undo, redo and paste change the kind from outside.
            root.TrackPropertyValue(node, _ =>
            {
                if (node.managedReferenceId != shown)
                {
                    Show();
                }
            });
            return root;

            void Show()
            {
                shown = node.managedReferenceId;
                int index = node.managedReferenceValue is { } value ? kinds.IndexOf(value.GetType()) + 1 : 0;
                picker.SetValueWithoutNotify(names[index]);
                fields.Clear();
                if (index == 0)
                {
                    return;
                }

                SerializedProperty child = node.Copy();
                SerializedProperty end = node.GetEndProperty();
                for (bool more = child.NextVisible(true);
                    more && !SerializedProperty.EqualContents(child, end);
                    more = child.NextVisible(false))
                {
                    var field = new PropertyField(child.Copy());
                    field.Bind(node.serializedObject);
                    fields.Add(field);
                }
            }
        }
    }
}
