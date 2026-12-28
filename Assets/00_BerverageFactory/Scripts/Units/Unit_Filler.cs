using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Cysharp.Threading.Tasks;


namespace FBFactory
{
    public class Unit_Filler : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("output", _producedProduct);
        }

        public override UnitType UnitType => UnitType.Filler;
        public override bool IsProcessing => _isProcessing;

        protected override float ProcessTime => 0.81f;
        protected override float ChangeoverTime => 45f;

        [SerializeField, Range(0f, 1f)] private float _defectRate;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            if (materialSetup.TryGetMaterials(MaterialType.Filling, out var materials))
            {
                _filling = materials[0];
                _fillAmount = Mathf.RoundToInt(materialSetup.GetBeverageQuantity(MaterialType.Filling));
            }
        }
        [SerializeField, ReadOnly] private bool _isProcessing;

        private List<Beverage> _infeedMaterials = new();
        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct;

        private MaterialScriptableObject _filling;
        private int _fillAmount = 0;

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

            // 다음 제품 가공 시작 - 현재는 맨 앞 걸 가져오지만, 추후에는 infeed에서 unit이랑 제일 가까운 걸로 가져올 수 있다)
            //                     ㄴ 다만 시뮬레이션은 unit 기준이기에, 딱히 필요없을 것 같기도 함
            Beverage bottle = (_infeedMaterials.Count > 0 ? _infeedMaterials[0] : null);
            if (bottle)
            {
                if (!LineController.CanProcessMaterial(this, bottle))
                    return;

                RemoveIssue(UnitIssueType.UpstreamUnavailable);
                _infeedMaterials.Remove(bottle);

                bool shouldCreateDefect = _defectRate >= 1f || UnityEngine.Random.value < _defectRate;
                Fill(bottle, shouldCreateDefect);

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

        private void Fill(Beverage bottle, bool shouldCreateDefect)
        {
            int fillAmount = math.max(bottle.MaxML, _fillAmount);
            // ㄴ Reason - Max - Bottle capacity를 초과한 filling이 들어갔을 경우 (what-if version scenario)
            // ㄴ TODO: 추후 what-if에서 일부 beverage는 fill less

            bottle.SetFilling(_filling, shouldCreateDefect ? 0 : fillAmount);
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
            Beverage beverage = other.transform.GetComponentInChildren<Beverage>();
            if (beverage != null && _infeedMaterials.Contains(beverage) && CanReleaseInfeedMaterial(beverage))
                _infeedMaterials.Remove(beverage);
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
