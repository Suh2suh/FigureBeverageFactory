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


        public void AddToPack(Beverage beverage)
        {
            _beverages.Add(new BeverageData(beverage));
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
