using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FBFactory.Editor
{
    public static class ProductionPathMarkdownExporter
    {
        public const string OutputPath = "ForAgent/Data/Path/ProductionPaths.md";

        public static string GetAbsoluteOutputPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(projectRoot, OutputPath));
        }

        public static string BuildContent(LineController controller)
        {
            if (controller == null)
                throw new ArgumentNullException(nameof(controller));

            SerializedObject serializedController = new SerializedObject(controller);
            serializedController.UpdateIfRequiredOrScript();
            SerializedProperty normalPath = serializedController.FindProperty("_normalProductionPath");
            SerializedProperty figurePath = serializedController.FindProperty("_figureProductionPath");
            if (normalPath == null || figurePath == null)
                throw new InvalidOperationException("LineController production path fields were not found.");

            var content = new StringBuilder();
            content.AppendLine("# Production Paths");
            content.AppendLine();
            content.AppendLine("## SOURCE");
            content.AppendLine($"- Scene: `{EscapeInline(controller.gameObject.scene.path)}`");
            content.AppendLine($"- LineController: `{EscapeInline(controller.name)} [{GetTypeName(controller)}]`");
            content.AppendLine($"- Scene state: {(controller.gameObject.scene.isDirty ? "UNSAVED_CHANGES_PRESENT" : "NO_UNSAVED_CHANGES_DETECTED")}");
            content.AppendLine("- Snapshot source: current serialized Editor state; the scene asset is not saved by this export.");
            content.AppendLine();
            content.AppendLine("## READ_GUIDE");
            content.AppendLine("- Read only the requested route chapter: `NORMAL` or `FIGURE`.");
            content.AppendLine("- Each line is one serialized connection: PrevUnit -> ordered Conveyers -> NextUnit.");
            content.AppendLine("- `[Type]` is the Unity component type. Converter directions are listed in serialized order in `directions={converter@local(x,y,z),...}` after the connection graph.");
            content.AppendLine("- `END` is a null NextUnit on the last Production connection; `NULL` is another explicit null; `MISSING` is a broken reference.");
            content.AppendLine("- `path=` appears only when distinct objects share the same name and component type; each path segment has a sibling index for disambiguation.");
            content.AppendLine();
            AppendPath(content, "NORMAL", normalPath);
            AppendPath(content, "FIGURE", figurePath);
            return content.ToString().Replace("\r\n", "\n");
        }

        public static bool WriteIfChanged(string content)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));

            string absolutePath = GetAbsoluteOutputPath();
            string normalizedContent = content.Replace("\r\n", "\n");
            if (File.Exists(absolutePath) && File.ReadAllText(absolutePath, Encoding.UTF8).Replace("\r\n", "\n") == normalizedContent)
                return false;

            Directory.CreateDirectory(Path.GetDirectoryName(absolutePath));
            File.WriteAllText(absolutePath, normalizedContent, new UTF8Encoding(false));
            return true;
        }

        private static void AppendPath(StringBuilder content, string chapter, SerializedProperty pathProperty)
        {
            content.AppendLine($"## {chapter}");
            SerializedProperty nameProperty = RequireProperty(pathProperty, "Name");
            content.AppendLine($"{EscapeInline(nameProperty.stringValue)}");
            SerializedProperty connections = RequireProperty(pathProperty, "Connections");
            int connectionCount = connections.arraySize;

            int lastProductionConnectionIndex = -1;
            var identityCounts = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<EntityId>>();
            for (int connectionIndex = 0; connectionIndex < connectionCount; connectionIndex++)
            {
                SerializedProperty connection = connections.GetArrayElementAtIndex(connectionIndex);
                SerializedProperty typeProperty = RequireProperty(connection, "Type");
                if (typeProperty.enumValueIndex == (int)ConnectionType.Production)
                    lastProductionConnectionIndex = connectionIndex;

                AddIdentity(connection, "PrevUnit", identityCounts);
                AddIdentity(connection, "NextUnit", identityCounts);
                SerializedProperty conveyers = RequireProperty(connection, "Conveyers");
                for (int i = 0; i < conveyers.arraySize; i++)
                    AddIdentity(conveyers.GetArrayElementAtIndex(i), identityCounts);
                SerializedProperty directions = RequireProperty(connection, "ConverterDirections");
                for (int i = 0; i < directions.arraySize; i++)
                    AddIdentity(directions.GetArrayElementAtIndex(i).FindPropertyRelative("Converter"), identityCounts);
            }

            for (int connectionIndex = 0; connectionIndex < connectionCount; connectionIndex++)
            {
                SerializedProperty connection = connections.GetArrayElementAtIndex(connectionIndex);
                SerializedProperty typeProperty = RequireProperty(connection, "Type");
                SerializedProperty previousUnitProperty = RequireProperty(connection, "PrevUnit");
                SerializedProperty nextUnitProperty = RequireProperty(connection, "NextUnit");
                string connectionType = "UNKNOWN";
                if (typeProperty != null && typeProperty.enumValueIndex >= 0 &&
                    typeProperty.enumValueIndex < typeProperty.enumDisplayNames.Length)
                    connectionType = typeProperty.enumDisplayNames[typeProperty.enumValueIndex];
                var nodes = new StringBuilder();
                nodes.Append(DescribeReference(previousUnitProperty, identityCounts));
                UnityEngine.Object nextUnit = nextUnitProperty.objectReferenceValue;
                string nextUnitDescription = nextUnit != null
                    ? DescribeObject(nextUnit, identityCounts)
                    : nextUnitProperty.objectReferenceEntityIdValue != EntityId.None
                        ? "MISSING"
                        : typeProperty.enumValueIndex == (int)ConnectionType.Production &&
                          connectionIndex == lastProductionConnectionIndex
                            ? "END"
                            : "NULL";
                SerializedProperty conveyers = RequireProperty(connection, "Conveyers");
                var directionEntries = new System.Collections.Generic.List<string>();
                for (int conveyerIndex = 0; conveyerIndex < conveyers.arraySize; conveyerIndex++)
                {
                    SerializedProperty conveyerProperty = conveyers.GetArrayElementAtIndex(conveyerIndex);
                    nodes.Append(" -> ").Append(DescribeReference(conveyerProperty, identityCounts));
                }

                SerializedProperty converterDirections = RequireProperty(connection, "ConverterDirections");
                for (int converterIndex = 0; converterIndex < converterDirections.arraySize; converterIndex++)
                {
                    SerializedProperty setting = converterDirections.GetArrayElementAtIndex(converterIndex);
                    SerializedProperty converterProperty = RequireProperty(setting, "Converter");
                    SerializedProperty directionProperty = RequireProperty(setting, "LocalDirection");
                    Vector3 direction = directionProperty.vector3Value;
                    directionEntries.Add($"{DescribeReference(converterProperty, identityCounts)}@local({Format(direction.x)},{Format(direction.y)},{Format(direction.z)})");
                }
                string directionSuffix = directionEntries.Count == 0
                    ? string.Empty
                    : $" ; directions={{{string.Join(",", directionEntries)}}}";
                content.AppendLine($"{connectionType}: {nodes} -> {nextUnitDescription}{directionSuffix}");
            }
        }

        private static SerializedProperty RequireProperty(SerializedProperty parent, string propertyName)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property == null)
                throw new InvalidOperationException($"Serialized property '{propertyName}' was not found.");
            return property;
        }

        private static void AddIdentity(SerializedProperty parent, string propertyName, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<EntityId>> counts)
        {
            AddIdentity(parent.FindPropertyRelative(propertyName), counts);
        }

        private static void AddIdentity(SerializedProperty property, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<EntityId>> counts)
        {
            UnityEngine.Object target = property.objectReferenceValue;
            if (target == null)
                return;
            string key = target.name + "|" + GetTypeName(target);
            if (!counts.TryGetValue(key, out var ids))
                counts[key] = ids = new System.Collections.Generic.HashSet<EntityId>();
            ids.Add(target.GetEntityId());
        }

        private static string DescribeReference(SerializedProperty referenceProperty, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<EntityId>> counts)
        {
            UnityEngine.Object target = referenceProperty.objectReferenceValue;
            if (target != null)
                return DescribeObject(target, counts);
            return referenceProperty.objectReferenceEntityIdValue != EntityId.None ? "MISSING" : "NULL";
        }

        private static string DescribeObject(UnityEngine.Object target, System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<EntityId>> counts)
        {
            if (target == null)
                return "NULL";

            Component component = target as Component;
            GameObject gameObject = component != null ? component.gameObject : target as GameObject;
            string typeName = GetTypeName(target);
            string identity = $"{EscapeInline(target.name)} [{typeName}]";
            string key = target.name + "|" + typeName;
            if (gameObject != null && counts.TryGetValue(key, out var ids) && ids.Count > 1)
                identity += $" path={EscapeInline(GetIndexedHierarchyPath(gameObject.transform))}";
            return identity;
        }

        private static string GetTypeName(UnityEngine.Object target)
        {
            Component component = target as Component;
            return component == null ? target.GetType().Name : component.GetType().Name;
        }

        private static string GetIndexedHierarchyPath(Transform target)
        {
            var segments = new System.Collections.Generic.Stack<string>();
            Transform current = target;
            while (current != null)
            {
                segments.Push($"{EscapeInline(current.name)}#{current.GetSiblingIndex() + 1}");
                current = current.parent;
            }
            return string.Join("/", segments.ToArray());
        }

        private static string Format(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string EscapeInline(string value)
        {
            return (value ?? string.Empty).Replace("`", "'").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
