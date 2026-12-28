using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FBFactory
{
    public abstract class ProcessingUnit : EquipmentBase
    {
        protected virtual float ProcessTime => 0f;
        protected virtual float ChangeoverTime => 0f;

        [SerializeField, ReadOnly] private float _processTime;
        [SerializeField, ReadOnly] private float _changeoverTime;
        [SerializeField, ReadOnly] private bool _isChangingOver;
        [SerializeField, ReadOnly] private float _remainingChangeoverTime;

        private Action<ProcessingUnit> _onChangeOverComplete;
        private LineController _lineController;
        private float _changeoverEndTime;

        internal virtual void WriteQaMaterials() { }

        protected void WriteQaMaterial(string slot, FactoryMaterial material)
        {
            if (material != null)
                FbfQaLog.MaterialEvent("snapshot-unit-material", material, $"unit={FbfQaLog.Identify(this)} slot={slot}");
        }

        protected void WriteQaQueue<T>(string queueName, System.Collections.Generic.IReadOnlyList<T> materials) where T : FactoryMaterial
        {
            for (int index = 0; index < materials.Count; index++)
                WriteQaMaterial($"{queueName}[{index}]", materials[index]);
        }

        protected void SetProcessing(ref bool processing, bool isProcessing)
        {
            bool previous = processing;
            processing = isProcessing;
            if (previous != isProcessing && FbfQaLog.IsEnabled)
                FbfQaLog.Write("processing", FbfQaLog.Identify(this), GetQaOrderId(), $"active={isProcessing}");
        }

        private string GetQaOrderId()
        {
            return _lineController != null && this != null
                ? _lineController.GetCurrentOrder(this)?.OrderId
                : null;
        }

        public abstract UnitType UnitType { get; }
        public abstract bool HasOwnedMaterialWithOrderId(string productionOrderId);
        public virtual bool IsProcessing => false;
        public bool IsChangingOver => _isChangingOver;
        protected LineController LineController => _lineController;

        protected bool CanContinueProduction()
        {
            return _state == PackMLState.Execute &&
                   !_isChangingOver;
        }

        protected bool CanReleaseInfeedMaterial(FactoryMaterial material)
        {
            if (material == null || !material.gameObject.activeInHierarchy || material.Owner != this)
                return true;

            // Keep the queue entry until a belt can take ownership or the unit processes it.
            return _lineController != null && _lineController.TryReleaseInfeedMaterial(this, material);
        }

        private void OnValidate()
        {
            _processTime = ProcessTime;
            _changeoverTime = ChangeoverTime;
        }

        private void Update()
        {
            if (_isChangingOver)
                _remainingChangeoverTime = Mathf.Max(0f, _changeoverEndTime - Time.time);

            if (_mode != PackMLMode.Production ||
                _state != PackMLState.Execute)
                return;

            ExecuteProduction();
        }

        protected abstract void ExecuteProduction();

        public void SetupMaterial(OrderMaterialSetup materialSetup)
        {
            if (_state != PackMLState.Stopped)
                return;

            _isChangingOver = true;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("changeover-start", FbfQaLog.Identify(this), GetQaOrderId(), $"duration={ChangeoverTime}");
            _changeoverEndTime = Time.time + ChangeoverTime;
            _remainingChangeoverTime = ChangeoverTime;
            OnSetupMaterial(materialSetup);
            Invoke(nameof(CompleteChangeOver), ChangeoverTime);
        }

        private void CompleteChangeOver()
        {
            _isChangingOver = false;
            _remainingChangeoverTime = 0f;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("changeover-complete", FbfQaLog.Identify(this), GetQaOrderId(), null);
            _onChangeOverComplete?.Invoke(this);
        }

        public void SetChangeOverCompleteCallback(Action<ProcessingUnit> callback)
        {
            _onChangeOverComplete = callback;
        }

        public void SetLineController(LineController lineController)
        {
            _lineController = lineController;
        }

        protected virtual void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            LineController.ProductionOrderData currentOrder = _lineController?.GetCurrentOrder(this);
            string productionSequence = currentOrder == null
                ? "-"
                : currentOrder.SourceOrder.ProductionSequence.ToString();

            string label =
                $"[{name}]\n" +
                $"State: {State}\n" +
                $"Order Sequence: {productionSequence}\n" +
                $"ChangeOver: {IsChangingOver} ({_remainingChangeoverTime:0.0}s)";

            GUIStyle style = new(EditorStyles.label);
            style.normal.textColor = GetGizmoTextColor();
            Handles.Label(transform.position + Vector3.up * 2f, label, style);
        }

        private Color GetGizmoTextColor()
        {
            if (IsChangingOver)
                return Color.yellow;

            if (State == PackMLState.Execute)
                return Color.green;

            if (State == PackMLState.Stopped)
                return Color.red;

            return Color.white;
        }
#endif
    }
}
