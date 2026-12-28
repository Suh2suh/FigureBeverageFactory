using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;


namespace FBFactory
{
    /// <summary>
    /// Bottle에 Coding
    /// - 유통기한/제조일자/생산시간 => Time 기반 설정
    /// - LOT (하나의 production order 이하 만들어진 품목들 - sprint 느낌)
    /// </summary>
    public class Unit_Coder : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("output", _producedProduct);
        }

        public override UnitType UnitType => UnitType.Coder;
        public override bool IsProcessing => _isProcessing;

        [SerializeField] private string _code = "LOT001";  // v1에서는 고정 TODO : 추후 version에서 detailize
        protected override float ProcessTime => 0.70f;
        protected override float ChangeoverTime => 5f;

        [SerializeField, Range(0f, 1f)] private float _defectRate;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            // TODO: materialSetup 기반으로 Coder 재료를 설정한다.
        }
        [SerializeField, ReadOnly] private bool _isProcessing;

        private List<Beverage> _infeedMaterials = new();
        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct;

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            if (string.IsNullOrEmpty(productionOrderId))
                return false;

            if (_producedProduct != null && _producedProduct.ProductionOrderId == productionOrderId)
                return true;

            foreach (Beverage beverage in _infeedMaterials)
            {
                if (beverage != null && beverage.ProductionOrderId == productionOrderId)
                    return true;
            }

            return false;
        }


        protected override void ExecuteProduction()
        {
            // 가공 중일 시 대기
            if (_isProcessing)
            {
                if (Time.time >= _processCompleteTime)
                    SetProcessing(ref _isProcessing, false);
                else
                    return;
            }

            // 완제품 출하 시도
            if (_producedProduct != null)
            {
                if (!LineController.TryInsertMaterial(this, _producedProduct, ConnectionType.Production))
                {
                    AddIssue(UnitIssueType.DownstreamUnavailable);
                    return;
                }
                RemoveIssue(UnitIssueType.DownstreamUnavailable);
                LineController.OnUnitMaterialProcessed(this, 1);
                _producedProduct = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            Beverage bottle = (_infeedMaterials.Count > 0 ? _infeedMaterials[0] : null);
            if (bottle)
            {
                if (!LineController.CanProcessMaterial(this, bottle))
                    return;

                RemoveIssue(UnitIssueType.UpstreamUnavailable);
                _infeedMaterials.Remove(bottle);

                if (_defectRate < 1f && Random.value >= _defectRate)
                    Code(bottle);

                _producedProduct = bottle;
                _producedProduct.gameObject.SetActive(false);
                SetProcessing(ref _isProcessing, true);
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private void Code(Beverage bottle)
        {
            bottle.SetCode("cooooddddeeee");
        }

        private void OnTriggerEnter(Collider other)
        {
            var beverage = other.transform.GetComponentInChildren<Beverage>();
            if (beverage != null && !_infeedMaterials.Contains(beverage))
            {
                beverage.Own(this);
                _infeedMaterials.Add(beverage);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            var beverage = other.transform.GetComponentInChildren<Beverage>();
            if (beverage != null)
            {
                if (_infeedMaterials.Contains(beverage) && CanReleaseInfeedMaterial(beverage))
                    _infeedMaterials.Remove(beverage);
            }
        }


        protected override UniTask OnAborting_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override UniTask OnClearing_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override UniTask OnResetting_PackML()
        {
            _processCompleteTime = Time.time;
            return UniTask.CompletedTask;
        }

        protected override UniTask OnStarting_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override async UniTask OnStopping_PackML()
        {
            SetProcessing(ref _isProcessing, false);
            await UniTask.Yield(PlayerLoopTiming.Update);
        }


    }
}
