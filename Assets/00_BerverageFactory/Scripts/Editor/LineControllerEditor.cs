using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;
using System.IO;
using UnityEngine.SceneManagement;

namespace FBFactory.Editor
{
    [CustomEditor(typeof(LineController))]
    public class LineControllerEditor : UnityEditor.Editor
    {
        private enum ProductionPathStatus
        {
            Missing,
            UpToDate,
            UpdateRequired,
            Error
        }

        private enum PathSelection
        {
            Normal,
            Figure
        }

        private PathSelection _pathSelection;
        private ConnectionType _connectionType;
        private bool _isBuilding;
        private ProcessingUnit _previousUnit;
        private readonly List<Unit_ConveyerBelt> _pendingConveyers = new();
        private readonly List<PendingConnection> _pendingConnections = new();
        private ProductionPathStatus _productionPathStatus;
        private string _productionPathStatusMessage = "Checking production path file...";
        private double _nextStatusCheckTime;
        private bool _statusCheckScheduled;
        private const double k_statusCheckIntervalSeconds = 5.0;

        private class PendingConnection
        {
            public ProcessingUnit PreviousUnit;
            public ProcessingUnit NextUnit;
            public ConnectionType Type;
            public List<Unit_ConveyerBelt> Conveyers = new();
            public List<ConverterDirectionSetting> ConverterDirections = new();
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            LineController lineController = (LineController)target;

            DrawProductionPathExport(lineController);

            if (GUILayout.Button("CollectAllProcessingUnits"))
                lineController.CollectAllProcessingUnits();

            if (GUILayout.Button("Refresh All Converter Directions"))
                RefreshAllConverterDirections();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Production Path Builder", EditorStyles.boldLabel);
            _pathSelection = (PathSelection)EditorGUILayout.EnumPopup("Path", _pathSelection);

            if (!_isBuilding)
            {
                if (GUILayout.Button("Start Path Builder"))
                    StartPathBuilder();
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Scene에서 Unit → Conveyor/Converter → 다음 Unit 순서로 클릭하세요.",
                    MessageType.Info);

                EditorGUI.BeginDisabledGroup(_previousUnit != null);
                _connectionType = (ConnectionType)EditorGUILayout.EnumPopup("Current Connection Type", _connectionType);
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.LabelField("Previous Unit", _previousUnit == null ? "None" : _previousUnit.name);
                EditorGUILayout.LabelField("Pending Conveyers", _pendingConveyers.Count.ToString());
                EditorGUILayout.LabelField("Pending Connections", _pendingConnections.Count.ToString());

                if (GUILayout.Button("Start New Connection"))
                    StartNewConnection();

                EditorGUI.BeginDisabledGroup(_previousUnit == null || _pendingConveyers.Count == 0);
                if (GUILayout.Button("Complete Connection (No Next Unit)"))
                    CompleteConnectionWithoutNextUnit();
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button("Finish Path Builder"))
                    FinishPathBuilder();

                if (GUILayout.Button("Cancel Path Builder"))
                    CancelPathBuilder();
            }

            if (GUI.changed)
            {
                ScheduleStatusCheck();
                SceneView.RepaintAll();
            }
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += ScheduleStatusCheck;
            EditorApplication.hierarchyChanged += ScheduleStatusCheck;
            EditorApplication.projectChanged += ScheduleStatusCheck;
            EditorApplication.update += CheckProductionPathStatusPeriodically;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            RefreshProductionPathStatus();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= ScheduleStatusCheck;
            EditorApplication.hierarchyChanged -= ScheduleStatusCheck;
            EditorApplication.projectChanged -= ScheduleStatusCheck;
            EditorApplication.update -= CheckProductionPathStatusPeriodically;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            EditorApplication.delayCall -= RunScheduledStatusCheck;
            _statusCheckScheduled = false;
        }

        private void DrawProductionPathExport(LineController lineController)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Production Path Markdown", EditorStyles.boldLabel);

            MessageType messageType = _productionPathStatus switch
            {
                ProductionPathStatus.Missing => MessageType.Warning,
                ProductionPathStatus.UpToDate => MessageType.Info,
                ProductionPathStatus.UpdateRequired => MessageType.Warning,
                _ => MessageType.Error
            };
            EditorGUILayout.HelpBox(_productionPathStatusMessage, messageType);

            if (lineController.gameObject.scene.isDirty)
            {
                EditorGUILayout.HelpBox(
                    "The active Scene has unsaved changes. The export uses the current in-memory Scene and will not save the Scene.",
                    MessageType.Warning);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Check Path Markdown"))
                RefreshProductionPathStatus();

            Color previousColor = GUI.backgroundColor;
            if (_productionPathStatus == ProductionPathStatus.Missing ||
                _productionPathStatus == ProductionPathStatus.UpdateRequired ||
                _productionPathStatus == ProductionPathStatus.Error)
            {
                GUI.backgroundColor = new Color(1f, 0.72f, 0.28f);
            }

            try
            {
                if (GUILayout.Button("Update Path Data for Agents"))
                    WriteProductionPathMarkdown(lineController);
            }
            finally
            {
                GUI.backgroundColor = previousColor;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void WriteProductionPathMarkdown(LineController lineController)
        {
            try
            {
                string content = ProductionPathMarkdownExporter.BuildContent(lineController);
                bool wasWritten = ProductionPathMarkdownExporter.WriteIfChanged(content);
                RefreshProductionPathStatus();
                Debug.Log(wasWritten
                    ? $"Production path Markdown updated: {ProductionPathMarkdownExporter.OutputPath}"
                    : $"Production path Markdown is already current: {ProductionPathMarkdownExporter.OutputPath}",
                    lineController);
            }
            catch (System.Exception exception)
            {
                _productionPathStatus = ProductionPathStatus.Error;
                _productionPathStatusMessage = $"Could not update the production path Markdown: {exception.Message}";
                Repaint();
                Debug.LogError(_productionPathStatusMessage, lineController);
            }
        }

        private void RefreshProductionPathStatus()
        {
            _nextStatusCheckTime = EditorApplication.timeSinceStartup + k_statusCheckIntervalSeconds;

            if (target is not LineController lineController)
                return;

            try
            {
                string outputPath = ProductionPathMarkdownExporter.GetAbsoluteOutputPath();
                if (!File.Exists(outputPath))
                {
                    _productionPathStatus = ProductionPathStatus.Missing;
                    _productionPathStatusMessage = $"Path Markdown is missing: {ProductionPathMarkdownExporter.OutputPath}";
                }
                else
                {
                    string currentContent = ProductionPathMarkdownExporter.BuildContent(lineController);
                    string savedContent = File.ReadAllText(outputPath);
                    bool isUpToDate = string.Equals(currentContent, savedContent, System.StringComparison.Ordinal);
                    _productionPathStatus = isUpToDate
                        ? ProductionPathStatus.UpToDate
                        : ProductionPathStatus.UpdateRequired;
                    _productionPathStatusMessage = isUpToDate
                        ? $"Path Markdown is up to date: {ProductionPathMarkdownExporter.OutputPath}"
                        : $"Path Markdown needs an update: {ProductionPathMarkdownExporter.OutputPath}";
                }
            }
            catch (System.Exception exception)
            {
                _productionPathStatus = ProductionPathStatus.Error;
                _productionPathStatusMessage = $"Could not check the production path Markdown: {exception.Message}";
            }

            Repaint();
        }

        private void ScheduleStatusCheck()
        {
            if (_statusCheckScheduled)
                return;

            _statusCheckScheduled = true;
            EditorApplication.delayCall += RunScheduledStatusCheck;
        }

        private void RunScheduledStatusCheck()
        {
            EditorApplication.delayCall -= RunScheduledStatusCheck;
            _statusCheckScheduled = false;
            RefreshProductionPathStatus();
        }

        private void CheckProductionPathStatusPeriodically()
        {
            if (EditorApplication.timeSinceStartup >= _nextStatusCheckTime)
                RefreshProductionPathStatus();
        }

        private void OnSceneSaved(Scene savedScene)
        {
            ScheduleStatusCheck();
        }

        private void OnSceneGUI()
        {
            if (!_isBuilding || Event.current.type != EventType.MouseDown || Event.current.button != 0)
                return;

            GameObject clickedObject = HandleUtility.PickGameObject(Event.current.mousePosition, false);
            if (clickedObject == null)
                return;

            ProcessingUnit clickedUnit = clickedObject.GetComponentInParent<ProcessingUnit>();
            Unit_ConveyerBelt clickedConveyer = clickedObject.GetComponentInParent<Unit_ConveyerBelt>();

            if (clickedUnit != null)
                SelectUnit(clickedUnit);
            else if (clickedConveyer != null)
                SelectConveyer(clickedConveyer);

            Event.current.Use();
            Repaint();
        }

        private void StartPathBuilder()
        {
            _connectionType = ConnectionType.Production;
            _isBuilding = true;
            _previousUnit = null;
            _pendingConveyers.Clear();
            _pendingConnections.Clear();
            SceneView.RepaintAll();
        }

        private void StartNewConnection()
        {
            _previousUnit = null;
            _pendingConveyers.Clear();
            SceneView.RepaintAll();
        }

        private void FinishPathBuilder()
        {
            if (_pendingConnections.Count > 0)
                ApplyPendingConnections();

            _isBuilding = false;
            _previousUnit = null;
            _pendingConveyers.Clear();
            _pendingConnections.Clear();
            SceneView.RepaintAll();
        }

        private void CancelPathBuilder()
        {
            _isBuilding = false;
            _previousUnit = null;
            _pendingConveyers.Clear();
            _pendingConnections.Clear();
            SceneView.RepaintAll();
        }

        private void SelectUnit(ProcessingUnit processingUnit)
        {
            if (_previousUnit == null)
            {
                _previousUnit = processingUnit;
                return;
            }

            if (_previousUnit == processingUnit || _pendingConveyers.Count == 0)
                return;

            AddPendingConnection(processingUnit);
            _previousUnit = processingUnit;
            _pendingConveyers.Clear();
        }

        private void CompleteConnectionWithoutNextUnit()
        {
            AddPendingConnection(null);
            _previousUnit = null;
            _pendingConveyers.Clear();
        }

        private void AddPendingConnection(ProcessingUnit nextUnit)
        {
            _pendingConnections.Add(new PendingConnection
            {
                PreviousUnit = _previousUnit,
                NextUnit = nextUnit,
                Type = _connectionType,
                Conveyers = new List<Unit_ConveyerBelt>(_pendingConveyers),
                ConverterDirections = CreateConverterDirectionSettings(_pendingConveyers)
            });

            string nextUnitName = nextUnit == null ? "null" : nextUnit.name;
            Debug.Log($"[PathBuilder] {_previousUnit.name} → {nextUnitName} Connection 임시 추가");
        }

        private void SelectConveyer(Unit_ConveyerBelt conveyer)
        {
            if (_previousUnit == null || _pendingConveyers.Contains(conveyer))
                return;

            _pendingConveyers.Add(conveyer);

        }

        private static List<ConverterDirectionSetting> CreateConverterDirectionSettings(
            List<Unit_ConveyerBelt> conveyers)
        {
            List<ConverterDirectionSetting> converterDirections = new();

            for (int index = 0; index < conveyers.Count; index++)
            {
                if (conveyers[index] is not ConverterConveyer converter)
                    continue;

                converterDirections.Add(new ConverterDirectionSetting
                {
                    Converter = converter,
                    LocalDirection = CalculateConverterLocalDirection(converter, index, conveyers)
                });
            }

            return converterDirections;
        }

        private static Vector3 CalculateConverterLocalDirection(
            ConverterConveyer converter,
            int converterIndex,
            List<Unit_ConveyerBelt> conveyers)
        {
            Vector3 previousWorldDirection = Vector3.zero;
            Vector3 nextWorldDirection = Vector3.zero;

            for (int index = converterIndex - 1; index >= 0; index--)
            {
                if (conveyers[index] is ConverterConveyer)
                    continue;

                previousWorldDirection = GetWorldMoveDirection(conveyers[index]);
                break;
            }

            for (int index = converterIndex + 1; index < conveyers.Count; index++)
            {
                if (conveyers[index] is ConverterConveyer)
                    continue;

                nextWorldDirection = GetWorldMoveDirection(conveyers[index]);
                break;
            }

            Vector3 worldDirection = previousWorldDirection + nextWorldDirection;
            if (worldDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                worldDirection = previousWorldDirection != Vector3.zero
                    ? previousWorldDirection
                    : nextWorldDirection;
            }

            if (worldDirection == Vector3.zero)
                return GetLocalMoveDirection(converter);

            return converter.transform.InverseTransformDirection(worldDirection.normalized).normalized;
        }

        private static Vector3 GetWorldMoveDirection(Unit_ConveyerBelt conveyer)
        {
            SerializedObject serializedConveyer = new SerializedObject(conveyer);
            SerializedProperty directionProperty = serializedConveyer.FindProperty("_moveDirection");
            Vector3 localDirection = directionProperty == null
                ? Vector3.right
                : directionProperty.vector3Value.normalized;

            return conveyer.transform.TransformDirection(localDirection);
        }

        private void ApplyPendingConnections()
        {
            Undo.RecordObject(target, "Apply Production Path Connections");

            SerializedObject serializedLineController = new SerializedObject(target);
            string pathFieldName = _pathSelection == PathSelection.Normal
                ? "_normalProductionPath"
                : "_figureProductionPath";
            SerializedProperty pathProperty = serializedLineController.FindProperty(pathFieldName);

            if (pathProperty == null || !pathProperty.hasVisibleChildren)
            {
                Debug.LogError("선택한 ProductionPath가 LineController에 설정되어 있지 않습니다.");
                return;
            }

            SerializedProperty connectionsProperty = pathProperty.FindPropertyRelative("Connections");
            connectionsProperty.arraySize = _pendingConnections.Count;

            for (int connectionIndex = 0; connectionIndex < _pendingConnections.Count; connectionIndex++)
            {
                PendingConnection pendingConnection = _pendingConnections[connectionIndex];
                SerializedProperty connectionProperty = connectionsProperty.GetArrayElementAtIndex(connectionIndex);
                connectionProperty.FindPropertyRelative("PrevUnit").objectReferenceValue = pendingConnection.PreviousUnit;
                connectionProperty.FindPropertyRelative("NextUnit").objectReferenceValue = pendingConnection.NextUnit;
                connectionProperty.FindPropertyRelative("Type").enumValueIndex = (int)pendingConnection.Type;

                SerializedProperty conveyersProperty = connectionProperty.FindPropertyRelative("Conveyers");
                conveyersProperty.arraySize = pendingConnection.Conveyers.Count;
                for (int index = 0; index < pendingConnection.Conveyers.Count; index++)
                    conveyersProperty.GetArrayElementAtIndex(index).objectReferenceValue = pendingConnection.Conveyers[index];

                SerializedProperty converterDirectionsProperty = connectionProperty.FindPropertyRelative("ConverterDirections");
                converterDirectionsProperty.arraySize = pendingConnection.ConverterDirections.Count;
                for (int index = 0; index < pendingConnection.ConverterDirections.Count; index++)
                {
                    ConverterDirectionSetting pendingDirection = pendingConnection.ConverterDirections[index];
                    SerializedProperty directionProperty = converterDirectionsProperty.GetArrayElementAtIndex(index);
                    directionProperty.FindPropertyRelative("Converter").objectReferenceValue = pendingDirection.Converter;
                    directionProperty.FindPropertyRelative("LocalDirection").vector3Value = pendingDirection.LocalDirection;
                }
            }

            serializedLineController.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            Debug.Log($"[PathBuilder] {_pendingConnections.Count}개 Connection 적용");
        }

        private void RefreshAllConverterDirections()
        {
            Undo.RecordObject(target, "Refresh All Converter Directions");

            SerializedObject serializedLineController = new SerializedObject(target);
            RefreshConverterDirectionsInPath(
                serializedLineController.FindProperty("_normalProductionPath"));
            RefreshConverterDirectionsInPath(
                serializedLineController.FindProperty("_figureProductionPath"));

            serializedLineController.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            Debug.Log("[PathBuilder] All Converter directions refreshed from Conveyers order.");
        }

        private static void RefreshConverterDirectionsInPath(SerializedProperty pathProperty)
        {
            if (pathProperty == null || !pathProperty.hasVisibleChildren)
                return;

            SerializedProperty connectionsProperty = pathProperty.FindPropertyRelative("Connections");
            for (int connectionIndex = 0; connectionIndex < connectionsProperty.arraySize; connectionIndex++)
            {
                SerializedProperty connectionProperty = connectionsProperty.GetArrayElementAtIndex(connectionIndex);
                SerializedProperty conveyersProperty = connectionProperty.FindPropertyRelative("Conveyers");
                List<Unit_ConveyerBelt> conveyers = new();

                for (int conveyerIndex = 0; conveyerIndex < conveyersProperty.arraySize; conveyerIndex++)
                {
                    Unit_ConveyerBelt conveyer = conveyersProperty
                        .GetArrayElementAtIndex(conveyerIndex)
                        .objectReferenceValue as Unit_ConveyerBelt;

                    if (conveyer != null)
                        conveyers.Add(conveyer);
                }

                List<ConverterDirectionSetting> converterDirections =
                    CreateConverterDirectionSettings(conveyers);
                SerializedProperty converterDirectionsProperty =
                    connectionProperty.FindPropertyRelative("ConverterDirections");
                converterDirectionsProperty.arraySize = converterDirections.Count;

                for (int directionIndex = 0; directionIndex < converterDirections.Count; directionIndex++)
                {
                    ConverterDirectionSetting converterDirection = converterDirections[directionIndex];
                    SerializedProperty directionProperty = converterDirectionsProperty
                        .GetArrayElementAtIndex(directionIndex);
                    directionProperty.FindPropertyRelative("Converter").objectReferenceValue = converterDirection.Converter;
                    directionProperty.FindPropertyRelative("LocalDirection").vector3Value = converterDirection.LocalDirection;
                }
            }
        }

        private static Vector3 GetLocalMoveDirection(ConverterConveyer converter)
        {
            SerializedObject serializedConverter = new SerializedObject(converter);
            SerializedProperty directionProperty = serializedConverter.FindProperty("_moveDirection");
            return directionProperty == null ? Vector3.right : directionProperty.vector3Value.normalized;

        }
    }
}
