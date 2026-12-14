using System;
using System.Collections.Generic;
using UnityEngine;

namespace FBFactory
{
    public class BeveragePack : FactoryMaterial
    {
        [SerializeField] private List<BeverageData> _beverages = new();

        public List<BeverageData> Beverages => _beverages;
        public int BeverageCount => _beverages.Count;


        public bool AddToPack(Beverage beverage)
        {
            if (beverage == null || string.IsNullOrEmpty(beverage.ProductionOrderId))
            {
                Debug.LogError($"[{nameof(BeveragePack)}] Beverage without ProductionOrderId cannot be added. Pack={name}");
                return false;
            }

            if (string.IsNullOrEmpty(ProductionOrderId))
                SetProductionOrderId(beverage.ProductionOrderId);

            if (ProductionOrderId != beverage.ProductionOrderId)
            {
                Debug.LogError($"[{nameof(BeveragePack)}] Mixed ProductionOrderId cannot be added. Pack={name}");
                return false;
            }

            _beverages.Add(new BeverageData(beverage));
            return true;
        }


        [Serializable]
        public struct BeverageData
        {
            [SerializeField] private int _maxML;
            [SerializeField] private int _filledML;
            [SerializeField] private MaterialScriptableObject _filling;
            [SerializeField] private bool _hasCap;
            [SerializeField] private Material _label;
            [SerializeField] private string _code;

            public BeverageData(Beverage beverage)
            {
                _maxML = beverage.MaxML;
                _filledML = beverage.FilledML;
                _filling = beverage.Filling;
                _hasCap = beverage.HasCap;
                _label = beverage.Label;
                _code = beverage.Code;
            }
        }


    }
}
