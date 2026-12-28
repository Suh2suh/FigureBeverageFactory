using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace FBFactory
{
    // Opt in before entering Play Mode via Tools/FBF/QA Logging.
    public sealed class FbfQaLog : MonoBehaviour
    {
        private const string k_editorPreference = "FBFactory.QaLogging";
        private const float k_snapshotSeconds = 5f;
        private const float k_stallSeconds = 30f;
        private static FbfQaLog _instance;
        private StreamWriter _writer;
        private float _nextSnapshot;
        private float _nextFlush;
        private float _lastProgress;
        private float _lastStall;
        private long _sequence;
        private bool _closing;

        public static bool IsEnabled => _instance != null && _instance._writer != null && !_instance._closing;

        [Serializable]
        private class Entry
        {
            public long sequence;
            public float simulatedTime;
            public float realTime;
            public int frame;
            public string eventType;
            public string subject;
            public string order;
            public string detail;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            bool enabled;
#if UNITY_EDITOR
            enabled = UnityEditor.EditorPrefs.GetBool(k_editorPreference, false);
#else
            enabled = Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--fbf-qa-log") ||
                Environment.GetEnvironmentVariable("FBF_QA_LOG") == "1";
#endif
            if (!enabled)
                return;

            try
            {
                string filename = $"fbf-qa-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.jsonl";
                string path = Path.Combine(Application.persistentDataPath, filename);
                GameObject host = new("FBF QA Log");
                _instance = host.AddComponent<FbfQaLog>();
                DontDestroyOnLoad(host);
                _instance._writer = new StreamWriter(path, false, new UTF8Encoding(false));
                _instance._lastProgress = Time.time;
                _instance._nextSnapshot = Time.realtimeSinceStartup + k_snapshotSeconds;
                Application.logMessageReceived += _instance.OnUnityLog;
                Write("run-start", Application.productName, null,
                    $"utc={DateTime.UtcNow:O} unity={Application.unityVersion} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} timeScale={Time.timeScale} fixedDeltaTime={Time.fixedDeltaTime}");
                _instance._writer?.Flush();
                Debug.Log($"[FBF QA] Writing {path}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FBF QA] Could not start logging: {exception.Message}");
            }
        }

        public static void Write(string eventType, string subject, string order, string detail)
        {
            if (!IsEnabled)
                return;

            try
            {
                Entry entry = new()
                {
                    sequence = ++_instance._sequence,
                    simulatedTime = Time.time,
                    realTime = Time.realtimeSinceStartup,
                    frame = Time.frameCount,
                    eventType = eventType,
                    subject = subject,
                    order = order,
                    detail = detail
                };
                _instance._writer.WriteLine(JsonUtility.ToJson(entry));
                if (IsProductionProgress(eventType))
                    _instance._lastProgress = Time.time;
            }
            catch (Exception)
            {
                _instance.CloseWriter();
                Debug.LogWarning("[FBF QA] Logging failed and was disabled.");
            }
        }

        private static bool IsProductionProgress(string eventType)
        {
            switch (eventType)
            {
                case "transfer":
                case "provenance":
                case "unit-output":
                case "source-released":
                case "yield":
                case "scrap":
                case "retained":
                case "material-retained":
                case "material-packed":
                case "material-palletized":
                case "finished-goods-arrival":
                    return true;
                default:
                    return false;
            }
        }

        public static string Identify(UnityEngine.Object target)
        {
            return target == null ? "-" : $"{target.name}#{target.GetEntityId()}";
        }

        public static void MaterialEvent(string eventType, FactoryMaterial material, string detail)
        {
            if (!IsEnabled || material == null)
                return;

            Write(eventType, Identify(material), material.ProductionOrderId,
                $"owner={Identify(material.Owner)} position={FormatVector(material.transform.position)} {detail}");
        }

        private static string FormatVector(Vector3 vector)
        {
            return FormattableString.Invariant($"({vector.x:R},{vector.y:R},{vector.z:R})");
        }

        private void Update()
        {
            if (!IsEnabled)
                return;

            if (Time.realtimeSinceStartup >= _nextFlush)
            {
                try
                {
                    _writer.Flush();
                    _nextFlush = Time.realtimeSinceStartup + 1f;
                }
                catch (Exception)
                {
                    CloseWriter();
                    Debug.LogWarning("[FBF QA] Flush failed and logging was disabled.");
                    return;
                }
            }

            bool stalled = Time.timeScale > 0f && Time.time - _lastProgress >= k_stallSeconds &&
                Time.time - _lastStall >= k_stallSeconds;
            if (stalled)
            {
                _lastStall = Time.time;
                Write("stall", null, null, "No recorded progress for 30 simulated seconds; diagnostic only.");
            }

            if (!stalled && Time.realtimeSinceStartup < _nextSnapshot)
                return;

            _nextSnapshot = Time.realtimeSinceStartup + k_snapshotSeconds;
            try
            {
                Write("snapshot", null, null, $"timeScale={Time.timeScale}");
                foreach (EquipmentBase equipment in FindObjectsByType<EquipmentBase>(FindObjectsInactive.Include))
                {
                    ProcessingUnit unit = equipment as ProcessingUnit;
                    Write("snapshot-unit", Identify(equipment), null,
                        $"state={equipment.State} issue={equipment.Issue} active={equipment.gameObject.activeInHierarchy}" +
                        (unit == null ? "" : $" processing={unit.IsProcessing} changingOver={unit.IsChangingOver}"));
                    if (equipment is Unit_ConveyerBelt belt)
                        belt.WriteQaMaterials();
                    if (unit == null)
                        continue;
                    unit.WriteQaMaterials();
                    foreach (Collider collider in unit.GetComponentsInChildren<Collider>(true))
                    {
                        if (!collider.isTrigger || collider.GetComponentInParent<ProcessingUnit>() != unit)
                            continue;
                        Bounds bounds = collider.bounds;
                        Write("snapshot-unit-trigger", Identify(unit), null,
                            $"collider={Identify(collider)} enabled={collider.enabled} center={FormatVector(bounds.center)} extents={FormatVector(bounds.extents)}");
                    }
                }

                foreach (LineController controller in FindObjectsByType<LineController>(FindObjectsInactive.Include))
                    controller.WriteQaSnapshot();
                foreach (MES mes in FindObjectsByType<MES>(FindObjectsInactive.Include))
                    mes.WriteQaSnapshot();

                foreach (FactoryMaterial material in FindObjectsByType<FactoryMaterial>(FindObjectsInactive.Include))
                {
                    StringBuilder bounds = new();
                    foreach (Collider collider in material.GetComponentsInChildren<Collider>(true))
                    {
                        if (collider.GetComponentInParent<FactoryMaterial>() != material)
                            continue;
                        Bounds worldBounds = collider.bounds;
                        bounds.Append($" collider={Identify(collider)} enabled={collider.enabled} trigger={collider.isTrigger}" +
                            $" center={FormatVector(worldBounds.center)} extents={FormatVector(worldBounds.extents)}");
                    }
                    MaterialEvent("snapshot-material", material,
                        $"active={material.gameObject.activeInHierarchy} rotation={FormatVector(material.transform.eulerAngles)}" + bounds);
                }
            }
            catch (Exception exception)
            {
                Write("snapshot-error", null, null, exception.ToString());
            }
        }

        private void OnUnityLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Write("unity-error", type.ToString(), null, message + "\n" + stackTrace);
        }

        private void CloseWriter()
        {
            _closing = true;
            Application.logMessageReceived -= OnUnityLog;
            try { _writer?.Dispose(); }
            catch (Exception) { }
            _writer = null;
        }

        private void OnApplicationQuit() => FinishRun();
        private void OnDestroy() => FinishRun();

        private void FinishRun()
        {
            if (!IsEnabled)
                return;
            Write("run-end", null, null, $"utc={DateTime.UtcNow:O}");
            CloseWriter();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/FBF/QA Logging")]
        private static void ToggleEditorLogging()
        {
            UnityEditor.EditorPrefs.SetBool(k_editorPreference, !UnityEditor.EditorPrefs.GetBool(k_editorPreference, false));
        }

        [UnityEditor.MenuItem("Tools/FBF/QA Logging", true)]
        private static bool ValidateEditorLogging()
        {
            UnityEditor.Menu.SetChecked("Tools/FBF/QA Logging", UnityEditor.EditorPrefs.GetBool(k_editorPreference, false));
            return true;
        }
#endif
    }
}
