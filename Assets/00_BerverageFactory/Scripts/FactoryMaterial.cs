using UnityEngine;

namespace FBFactory
{
    public class FactoryMaterial : MonoBehaviour
    {
        [SerializeField] private Rigidbody _rigidbody;
        [SerializeField, ReadOnly] private EquipmentBase _owner;
        [SerializeField, ReadOnly] private string _productionOrderId;

        public Rigidbody Rigidbody => _rigidbody;


        public EquipmentBase Owner => _owner;
        public string ProductionOrderId => _productionOrderId;


        public void Own(EquipmentBase owner)
        {
            EquipmentBase previousOwner = _owner;
            _owner = owner;
            if (previousOwner != owner && FbfQaLog.IsEnabled)
                FbfQaLog.MaterialEvent("transfer", this, $"from={FbfQaLog.Identify(previousOwner)} to={FbfQaLog.Identify(owner)}");
        }

        public void SetProductionOrderId(string productionOrderId)
        {
            if (string.IsNullOrEmpty(productionOrderId))
                return;

            if (!string.IsNullOrEmpty(_productionOrderId) && _productionOrderId != productionOrderId)
            {
                Debug.LogError($"[{nameof(FactoryMaterial)}] ProductionOrderId cannot be changed after assignment. Material={name}, Current={_productionOrderId}, Requested={productionOrderId}");
                return;
            }

            bool wasUnassigned = string.IsNullOrEmpty(_productionOrderId);
            _productionOrderId = productionOrderId;
            if (wasUnassigned && FbfQaLog.IsEnabled)
                FbfQaLog.MaterialEvent("provenance", this, null);
        }
    }
}
