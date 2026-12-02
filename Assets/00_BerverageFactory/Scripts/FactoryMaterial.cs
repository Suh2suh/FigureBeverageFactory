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
            _owner = owner;
        }

        public void SetProductionOrderId(string productionOrderId)
        {
            _productionOrderId = productionOrderId;
        }
    }
}
