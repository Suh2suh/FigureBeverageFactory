using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_ConveyerBelt : LogisticsUnit
    {
        [SerializeField] private Vector3 _moveDirection = Vector3.right;
        [SerializeField] private float _velocityCmPerSecond = 1f;
        [SerializeField] private Transform _inputPoint;
        [SerializeField] private Transform _outputPoint;
        [SerializeField, ReadOnly] private float _capacity;
        [SerializeField, ReadOnly] private float _beltArea;
        [SerializeField, ReadOnly] private CapacityState _status;

        private readonly LayerMask _conveyerBeltMask = 1 << 7;
        private readonly List<FactoryMaterial> _materials = new();
        private readonly List<Collider> _materialColliders = new();
        private readonly List<Collider> _incomingColliders = new();
        private readonly List<Rect> _materialRects = new();
        private readonly List<float> _xPositions = new();
        private readonly List<Vector2> _zIntervals = new();
        private Collider[] _overlapBuffer = new Collider[16];
        private float _elapsedTime;

        public float Capacity => _capacity;
        public float BeltArea => _beltArea;

        internal void WriteQaMaterials()
        {
            FbfQaLog.Write("snapshot-belt", FbfQaLog.Identify(this), null,
                $"capacity={_capacity} status={_status} localDirection={_moveDirection.ToString("R")}");
            foreach (FactoryMaterial material in _materials)
                FbfQaLog.MaterialEvent("snapshot-belt-material", material, $"belt={FbfQaLog.Identify(this)}");
        }

        protected Vector3 MoveDirection => _moveDirection;

        protected void SetLocalMoveDirection(Vector3 localDirection)
        {
            _moveDirection = localDirection.normalized;
        }


        protected override UniTask OnResetting_PackML()
        {
            _elapsedTime = 0f;
            return UniTask.CompletedTask;
        }

        protected override UniTask OnStarting_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override async UniTask OnStopping_PackML()
        {
            await UniTask.Yield(PlayerLoopTiming.Update);
        }

        protected override UniTask OnAborting_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override UniTask OnClearing_PackML()
        {
            return UniTask.CompletedTask;
        }

        private void FixedUpdate()
        {
            UpdateStatus();

            if (_state == PackMLState.Execute)
            {
                MoveBelt();
            }
        }

        private void MoveBelt()
        {
            Vector3 direction = transform.TransformDirection(_moveDirection.normalized);
            float velocityMeterPerSecond = _velocityCmPerSecond * 0.01f;
            Vector3 movement = direction * velocityMeterPerSecond * Time.fixedDeltaTime;

            for (int i = _materials.Count - 1; i >= 0; i--)
            {
                FactoryMaterial material = _materials[i];

                if (material == null || !material.gameObject.activeInHierarchy)
                {
                    _materials.RemoveAt(i);
                    continue;
                }

                if (material.Owner != this)
                    continue;

                material.Rigidbody.MovePosition(material.Rigidbody.position + movement);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if ((_conveyerBeltMask.value & (1 << other.gameObject.layer)) != 0)
                return;

            Rigidbody materialRigidbody = other.attachedRigidbody;

            if (materialRigidbody == null)
                return;

            FactoryMaterial material = materialRigidbody.GetComponent<FactoryMaterial>();

            if (material != null && !_materials.Contains(material))
            {
                if (material.Owner is not ProcessingUnit)
                    material.Own(this);
                _materials.Add(material);
            }
        }

        internal bool ResumeReleasedInfeed(FactoryMaterial material, ProcessingUnit previousOwner)
        {
            if (material == null || !material.gameObject.activeInHierarchy || material.Owner != previousOwner)
                return false;

            Collider beltCollider = GetComponent<Collider>();
            if (beltCollider == null || !beltCollider.enabled ||
                !IsMaterialOverlappingBelt(material, beltCollider))
                return false;

            material.Own(this);
            if (!_materials.Contains(material))
                _materials.Add(material);
            return true;
        }

        private void OnTriggerExit(Collider other)
        {
            Rigidbody materialRigidbody = other.attachedRigidbody;

            if (materialRigidbody == null)
                return;

            FactoryMaterial material = materialRigidbody.GetComponent<FactoryMaterial>();

            if (material != null)
            {
                Collider beltCollider = GetComponent<Collider>();
                if (beltCollider == null || !IsMaterialOverlappingBelt(material, beltCollider))
                    _materials.Remove(material);
            }
        }


        public bool InsertMaterial(FactoryMaterial material, Quaternion? targetRotation = null)
        {
            if (_status == CapacityState.Full || material == null || _inputPoint == null ||
                !IsInputFootprintClear(material, targetRotation))
                return false;

            material.Own(this);
            if (targetRotation.HasValue)
                material.transform.SetPositionAndRotation(_inputPoint.position, targetRotation.Value);
            else
                material.transform.position = _inputPoint.position;
            material.gameObject.SetActive(true);

            if (!_materials.Contains(material))
                _materials.Add(material);

            return true;
        }

        private bool IsInputFootprintClear(FactoryMaterial incoming, Quaternion? targetRotation)
        {
            Transform incomingTransform = incoming.transform;
            Vector3 originalPosition = incomingTransform.position;
            Quaternion rotationDelta = targetRotation.HasValue
                ? targetRotation.Value * Quaternion.Inverse(incomingTransform.rotation)
                : Quaternion.identity;
            incoming.GetComponentsInChildren(true, _incomingColliders);
            bool hasGeometry = false;

            foreach (Collider collider in _incomingColliders)
            {
                if (!collider.enabled || collider.isTrigger)
                    continue;

                // Inactive colliders have no usable bounds. Transform their local geometry
                // into the prospective root pose without moving the material.
                if (collider is not BoxCollider box)
                    return false;

                Vector3 scale = box.transform.lossyScale;
                Vector3 halfSize = Vector3.Scale(box.size * 0.5f,
                    new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                if (halfSize.x <= 0f || halfSize.y <= 0f || halfSize.z <= 0f)
                    return false;

                hasGeometry = true;
                Vector3 center = _inputPoint.position + rotationDelta *
                    (box.transform.TransformPoint(box.center) - originalPosition);
                Quaternion boxRotation = rotationDelta * box.transform.rotation;
                int count;
                while (true)
                {
                    count = Physics.OverlapBoxNonAlloc(center, halfSize, _overlapBuffer,
                        boxRotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                    if (count < _overlapBuffer.Length)
                        break;
                    System.Array.Resize(ref _overlapBuffer, _overlapBuffer.Length * 2);
                }

                for (int i = 0; i < count; i++)
                {
                    FactoryMaterial other = GetColliderMaterial(_overlapBuffer[i]);
                    if (other != null && other != incoming && other.gameObject.activeInHierarchy)
                        return false;
                }

                // Newly inserted materials may not yet be present in the physics query.
                foreach (FactoryMaterial tracked in _materials)
                {
                    if (tracked == null || tracked == incoming || !tracked.gameObject.activeInHierarchy)
                        continue;

                    tracked.GetComponentsInChildren(false, _materialColliders);
                    foreach (Collider other in _materialColliders)
                    {
                        if (!other.enabled || other.isTrigger || GetColliderMaterial(other) != tracked)
                            continue;

                        Vector3 boxPosition = _inputPoint.position + rotationDelta *
                            (box.transform.position - originalPosition);
                        if (Physics.ComputePenetration(box, boxPosition,
                            boxRotation, other, other.transform.position, other.transform.rotation,
                            out _, out _))
                            return false;
                    }
                }
            }

            return hasGeometry;
        }

        private static FactoryMaterial GetColliderMaterial(Collider collider)
        {
            Rigidbody rigidbody = collider.attachedRigidbody;
            return rigidbody != null ? rigidbody.GetComponent<FactoryMaterial>() : null;
        }

        public CapacityState GetCapacityStatus()
        {
            return _status;
        }

        public bool HasMaterialWithOrderId(string productionOrderId)
        {
            if (string.IsNullOrEmpty(productionOrderId))
                return false;

            Collider beltCollider = GetComponent<Collider>();
            if (!gameObject.activeInHierarchy)
                return false;

            // InsertMaterial registers the material before the next physics trigger callback.
            foreach (FactoryMaterial material in _materials)
            {
                if (material == null || !material.gameObject.activeInHierarchy ||
                    material.ProductionOrderId != productionOrderId)
                    continue;

                // Missing geometry cannot prove that tracked WIP has left the belt.
                if (beltCollider == null || !beltCollider.enabled ||
                    IsMaterialOverlappingBelt(material, beltCollider, out bool hasCollider) || !hasCollider)
                    return true;
            }

            if (beltCollider == null || !beltCollider.enabled)
                return false;

            // A trigger callback can be delayed or missed when material is activated or moved.
            // Check the physical belt volume as well as the tracked list.
            Bounds beltBounds = beltCollider.bounds;
            int overlapCount;
            while (true)
            {
                overlapCount = Physics.OverlapBoxNonAlloc(beltBounds.center, beltBounds.extents,
                    _overlapBuffer, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Collide);
                if (overlapCount < _overlapBuffer.Length)
                    break;

                // A full buffer may be truncated. Grow and retry before deciding there is no WIP.
                System.Array.Resize(ref _overlapBuffer, _overlapBuffer.Length * 2);
            }

            for (int i = 0; i < overlapCount; i++)
            {
                Collider overlap = _overlapBuffer[i];
                Rigidbody materialRigidbody = overlap.attachedRigidbody;
                if (materialRigidbody == null)
                    continue;

                FactoryMaterial material = materialRigidbody.GetComponent<FactoryMaterial>();
                if (material != null && material.gameObject.activeInHierarchy &&
                    material.ProductionOrderId == productionOrderId &&
                    IsColliderOverlappingBelt(overlap, beltCollider))
                    return true;
            }

            return false;
        }

        private bool IsMaterialOverlappingBelt(FactoryMaterial material, Collider beltCollider)
        {
            return IsMaterialOverlappingBelt(material, beltCollider, out _);
        }

        private bool IsMaterialOverlappingBelt(FactoryMaterial material, Collider beltCollider, out bool hasCollider)
        {
            material.GetComponentsInChildren(false, _materialColliders);
            hasCollider = false;
            foreach (Collider materialCollider in _materialColliders)
            {
                if (!materialCollider.enabled)
                    continue;

                hasCollider = true;
                if (IsColliderOverlappingBelt(materialCollider, beltCollider))
                    return true;
            }

            return false;
        }

        private bool IsColliderOverlappingBelt(Collider materialCollider, Collider beltCollider)
        {
            return materialCollider != beltCollider && materialCollider.enabled &&
                materialCollider.gameObject.activeInHierarchy &&
                Physics.ComputePenetration(
                    beltCollider, beltCollider.transform.position, beltCollider.transform.rotation,
                    materialCollider, materialCollider.transform.position, materialCollider.transform.rotation,
                    out _, out _);
        }

        internal void UpdateStatus()
        {
            Collider beltCollider = GetComponent<Collider>();
            if (beltCollider == null || !beltCollider.enabled)
            {
                _capacity = 1f;
                _beltArea = 0f;
                _status = CapacityState.Full;
                return;
            }

            _capacity = CalculateCapacity(out _beltArea);

            if (_capacity <= 0f)
            {
                _status = CapacityState.Empty;
                return;
            }

            if (_capacity < 0.6f)
            {
                _status = CapacityState.Normal;
                return;
            }

            if (_capacity < 0.8f)
            {
                _status = CapacityState.High;
                return;
            }

            _status = CapacityState.Full;
        }

        #region ConveyerBelt Capacity Sensing

            internal float CalculateCapacity(out float beltArea)
            {
                Collider beltCollider = GetComponent<Collider>();

                if (beltCollider == null || !TryGetProjectedRect(beltCollider, out Rect beltRect))
                {
                    beltArea = 0f;
                    return 0f;
                }

                List<Rect> materialRects = _materialRects;
                materialRects.Clear();

                for (int i = _materials.Count - 1; i >= 0; i--)
                {
                    FactoryMaterial material = _materials[i];

                    if (material == null || !material.gameObject.activeInHierarchy)
                    {
                        _materials.RemoveAt(i);
                        continue;
                    }

                    if (!IsMaterialOverlappingBelt(material, beltCollider, out bool hasCollider))
                    {
                        if (!hasCollider && material.Owner == this)
                        {
                            beltArea = beltRect.width * beltRect.height;
                            return 1f;
                        }
                        continue;
                    }

                    Collider materialCollider = null;
                    foreach (Collider candidate in _materialColliders)
                    {
                        if (IsColliderOverlappingBelt(candidate, beltCollider))
                        {
                            materialCollider = candidate;
                            break;
                        }
                    }
                    if (materialCollider == null || !TryGetProjectedRect(materialCollider, out Rect materialRect))
                        continue;

                    materialRect = Rect.MinMaxRect(
                        Mathf.Max(materialRect.xMin, beltRect.xMin),
                        Mathf.Max(materialRect.yMin, beltRect.yMin),
                        Mathf.Min(materialRect.xMax, beltRect.xMax),
                        Mathf.Min(materialRect.yMax, beltRect.yMax));

                    if (materialRect.width > 0f && materialRect.height > 0f)
                        materialRects.Add(materialRect);
                }

                beltArea = beltRect.width * beltRect.height;

                if (beltArea <= 0f || materialRects.Count == 0)
                    return 0f;

                List<float> xPositions = _xPositions;
                xPositions.Clear();

                for (int i = 0; i < materialRects.Count; i++)
                {
                    xPositions.Add(materialRects[i].xMin);
                    xPositions.Add(materialRects[i].xMax);
                }

                xPositions.Sort();

                float occupiedArea = 0f;

                for (int i = 0; i < xPositions.Count - 1; i++)
                {
                    float leftX = xPositions[i];
                    float rightX = xPositions[i + 1];
                    float width = rightX - leftX;

                    if (width <= 0f)
                        continue;

                    float centerX = (leftX + rightX) * 0.5f;
                    List<Vector2> zIntervals = _zIntervals;
                    zIntervals.Clear();

                    for (int j = 0; j < materialRects.Count; j++)
                    {
                        Rect materialRect = materialRects[j];

                        if (centerX >= materialRect.xMin && centerX <= materialRect.xMax)
                            zIntervals.Add(new Vector2(materialRect.yMin, materialRect.yMax));
                    }

                    zIntervals.Sort((left, right) => left.x.CompareTo(right.x));
                    float occupiedZ = 0f;
                    float currentZMin = 0f;
                    float currentZMax = 0f;

                    for (int j = 0; j < zIntervals.Count; j++)
                    {
                        Vector2 zInterval = zIntervals[j];

                        if (j == 0)
                        {
                            currentZMin = zInterval.x;
                            currentZMax = zInterval.y;
                            continue;
                        }

                        if (zInterval.x <= currentZMax)
                        {
                            currentZMax = Mathf.Max(currentZMax, zInterval.y);
                            continue;
                        }

                        occupiedZ += currentZMax - currentZMin;
                        currentZMin = zInterval.x;
                        currentZMax = zInterval.y;
                    }

                    if (zIntervals.Count > 0)
                        occupiedZ += currentZMax - currentZMin;

                    occupiedArea += width * occupiedZ;
                }

                return Mathf.Clamp01(occupiedArea / beltArea);
            }

            private bool TryGetProjectedRect(Collider collider, out Rect rect)
            {
                float minX = float.MaxValue;
                float maxX = float.MinValue;
                float minZ = float.MaxValue;
                float maxZ = float.MinValue;

                BoxCollider boxCollider = collider as BoxCollider;
                Bounds bounds = collider.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner;
                    if (boxCollider != null)
                    {
                        Vector3 signs = new((i & 4) == 0 ? -1f : 1f,
                            (i & 2) == 0 ? -1f : 1f, (i & 1) == 0 ? -1f : 1f);
                        corner = boxCollider.transform.TransformPoint(
                            boxCollider.center + Vector3.Scale(boxCollider.size * 0.5f, signs));
                    }
                    else
                    {
                        corner = new Vector3((i & 4) == 0 ? bounds.min.x : bounds.max.x,
                            (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (i & 1) == 0 ? bounds.min.z : bounds.max.z);
                    }

                    Vector3 localPoint = transform.InverseTransformPoint(corner);
                    minX = Mathf.Min(minX, localPoint.x);
                    maxX = Mathf.Max(maxX, localPoint.x);
                    minZ = Mathf.Min(minZ, localPoint.z);
                    maxZ = Mathf.Max(maxZ, localPoint.z);
                }

                rect = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
                return true;
            }

            private bool TryGetMaterialInterval(Transform material, Vector3 position, out Vector2 interval)
            {
                Collider materialCollider = material.GetComponentInChildren<Collider>();

                if (materialCollider == null)
                {
                    interval = default;
                    return false;
                }

                Vector3 direction = transform.TransformDirection(_moveDirection.normalized);
                Bounds bounds = materialCollider.bounds;
                Vector3 boundsCenter = bounds.center + position - material.position;
                float center = Vector3.Dot(boundsCenter - _inputPoint.position, direction);
                float extent = Mathf.Abs(direction.x) * bounds.extents.x +
                               Mathf.Abs(direction.y) * bounds.extents.y +
                               Mathf.Abs(direction.z) * bounds.extents.z;

                interval = new Vector2(center - extent, center + extent);
                return true;
            }

        #endregion

        private void OnDrawGizmos()
        {
            Vector3 direction = transform.TransformDirection(_moveDirection.normalized);
            Vector3 startPosition = transform.position;
            Vector3 endPosition = startPosition + direction;
            Vector3 arrowBack = endPosition - direction * 0.2f;
            Vector3 arrowSide = Vector3.Cross(direction, Vector3.up).normalized;

            if (arrowSide == Vector3.zero)
                arrowSide = Vector3.Cross(direction, Vector3.right).normalized;

            Gizmos.color = _state == PackMLState.Execute ? Color.green : Color.red;
            Gizmos.DrawLine(startPosition, endPosition);
            Gizmos.DrawLine(endPosition, arrowBack + arrowSide * 0.1f);
            Gizmos.DrawLine(endPosition, arrowBack - arrowSide * 0.1f);

#if UNITY_EDITOR
            GUIStyle style = new GUIStyle(UnityEditor.EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = Color.white;

            string label = $"{_velocityCmPerSecond:0.##} cm/sec";
            Vector3 labelPosition = endPosition + Vector3.up * 0.2f;

            UnityEditor.Handles.Label(labelPosition, label, style);
#endif
        }
    }
}
