using System;
using System.Collections.Generic;
using System.Linq;
using BrunoCPF.Waymark.Authoring;
using UnityEditor;
using UnityEngine;

namespace BrunoCPF.Waymark.Editor
{
    /// <summary>What the Inspector knows about rule nodes: which kinds exist, their names, and how to copy one.</summary>
    internal static class RuleNodes
    {
        /// <summary>The classes a <c>[SerializeReference]</c> field can hold, by name.</summary>
        public static List<Type> KindsFor(SerializedProperty property)
        {
            Type? field = FieldTypeOf(property);
            return field is null
                ? new List<Type>()
                : TypeCache.GetTypesDerivedFrom(field)
                    .Where(static type => !type.IsAbstract && !type.IsGenericType && type.IsDefined(typeof(SerializableAttribute), false)
                        && type.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(NameOf, StringComparer.OrdinalIgnoreCase)
                    .ToList();
        }

        /// <summary>"Goal 2" in a list, as the problems say it; otherwise the field's name.</summary>
        public static string LabelOf(SerializedProperty property)
        {
            const string Item = ".Array.data[";
            string path = property.propertyPath;
            int start = path.LastIndexOf(Item, StringComparison.Ordinal);
            if (start < 0 || !path.EndsWith("]", StringComparison.Ordinal) || FieldTypeOf(property) is not { } type
                || !int.TryParse(path.Substring(start + Item.Length, path.Length - start - Item.Length - 1), out int index))
            {
                return property.displayName;
            }

            string kind = type.Name.EndsWith("Node", StringComparison.Ordinal) ? type.Name.Substring(0, type.Name.Length - 4) : type.Name;
            return $"{ObjectNames.NicifyVariableName(kind)} {index + 1}";
        }

        /// <summary>What the menu shows; a slash is a submenu.</summary>
        public static string NameOf(Type type) =>
            type.GetCustomAttributes(typeof(NodeNameAttribute), false).FirstOrDefault() is NodeNameAttribute named
                ? named.Name
                : ObjectNames.NicifyVariableName(type.Name);

        /// <summary>
        /// Duplicating a list entry makes both share their nodes, so editing one edits the other. This gives every later
        /// one a copy of its own.
        /// </summary>
        /// <returns>Whether anything was shared.</returns>
        public static bool Unshare(SerializedObject asset)
        {
            bool found = false;
            _ = asset.UpdateIfRequiredOrScript();
            while (FindShared(asset) is { } shared)
            {
                object node = shared.managedReferenceValue;
                object copy = Activator.CreateInstance(node.GetType())!;
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(node), copy);
                shared.managedReferenceValue = copy;
                _ = asset.ApplyModifiedPropertiesWithoutUndo();
                found = true;
            }

            return found;
        }

        private static Type? FieldTypeOf(SerializedProperty property)
        {
            // "Assembly Namespace.Type"
            string[] parts = property.managedReferenceFieldTypename.Split(' ');
            return parts.Length == 2 ? Type.GetType($"{parts[1]}, {parts[0]}") : null;
        }

        private static SerializedProperty? FindShared(SerializedObject asset)
        {
            var seen = new HashSet<long>();
            SerializedProperty property = asset.GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType == SerializedPropertyType.ManagedReference
                    && property.managedReferenceValue is RuleNode
                    && !seen.Add(property.managedReferenceId))
                {
                    return property.Copy();
                }
            }

            return null;
        }
    }
}
