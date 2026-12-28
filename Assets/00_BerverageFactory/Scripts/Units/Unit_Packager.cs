using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_Packager : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("output", _producedProduct);
            WriteQaQueue("retained", _retainedBottles);
        }

        public override UnitType UnitType => UnitType.Packager;
        public override bool IsProcessing => _isProcessing;

        protected override float ProcessTime => 7.80f;
        protected override float ChangeoverTime => 30f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            // TODO: materialSetup 기반으로 Packager 재료를 설정한다.
        }
        [SerializeField, ReadOnly] private bool _isProcessing;
        [SerializeField] private int _beveragePerPack = 6;
        [SerializeField] private GameObject _beveragePackPrefab;

        private readonly List<Beverage> _infeedMaterials = new();
        private readonly List<Beverage> _retainedBottles = new();
        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct;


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
                LineController.OnUnitMaterialProcessed(this, ((BeveragePack)_producedProduct).BeverageCount);
                _producedProduct = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            bool hasEnoughMaterials = (_infeedMaterials.Count >= _beveragePerPack);
            if (hasEnoughMaterials)
            {
                List<Beverage> candidateMaterials = _infeedMaterials.GetRange(0, _beveragePerPack);
                foreach (Beverage beverage in candidateMaterials)
                {
                    if (!LineController.CanProcessMaterial(this, beverage))
                        return;
                }

                RemoveIssue(UnitIssueType.UpstreamUnavailable);

                var package = Package(candidateMaterials);

                if (package == null)
                    return;

                _producedProduct = package;
                _producedProduct.gameObject.SetActive(false);
                SetProcessing(ref _isProcessing, true);
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private BeveragePack Package(List<Beverage> materials)
        {
            if (materials == null || materials.Count < _beveragePerPack)
                return null;

            Beverage firstBeverage = materials[0];
            if (firstBeverage == null || string.IsNullOrEmpty(firstBeverage.ProductionOrderId))
                return null;

            string productionOrderId = firstBeverage.ProductionOrderId;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i] != null && materials[i].ProductionOrderId == productionOrderId)
                    continue;

                Debug.LogError($"[Unit_Packager] Mixed ProductionOrderId detected while packaging at {name}.");
                return null;
            }

            if (_beveragePackPrefab == null)
                return null;

            BeveragePack beveragePack = Instantiate(_beveragePackPrefab, transform.position, Quaternion.identity)
                .GetComponent<BeveragePack>();
            if (beveragePack == null)
                return null;
            beveragePack.SetProductionOrderId(productionOrderId);
            beveragePack.Own(this);
            for (int i = 0; i < _beveragePerPack; i++)
            {
                Beverage beverage = materials[i];
                beveragePack.AddToPack(beverage);

                _infeedMaterials.Remove(beverage);
                if (FbfQaLog.IsEnabled)
                    FbfQaLog.MaterialEvent("material-packed", beverage, $"into={FbfQaLog.Identify(beveragePack)}");
                Destroy(beverage.gameObject);
            }
            return beveragePack;
        }

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            if (_producedProduct != null &&
                _producedProduct.ProductionOrderId == productionOrderId)
                return true;

            foreach (Beverage beverage in _infeedMaterials)
            {
                if (beverage != null && beverage.ProductionOrderId == productionOrderId)
                    return true;
            }

            return false;
        }

        public IReadOnlyList<Beverage> RetainedBottles => _retainedBottles;

        public void TryRetainResidualMaterialsForOrder(string productionOrderId)
        {
            if (_isProcessing || _producedProduct != null ||
                _infeedMaterials.Count <= 0 || _infeedMaterials.Count >= _beveragePerPack)
                return;

            for (int index = _infeedMaterials.Count - 1; index >= 0; index--)
            {
                Beverage beverage = _infeedMaterials[index];
                if (beverage == null || beverage.ProductionOrderId != productionOrderId)
                    continue;

                _retainedBottles.Add(beverage);
                if (FbfQaLog.IsEnabled)
                    FbfQaLog.MaterialEvent("material-retained", beverage, $"unit={FbfQaLog.Identify(this)}");
                _infeedMaterials.RemoveAt(index);
                beverage.gameObject.SetActive(false);
            }
        }


        private void OnTriggerEnter(Collider other)
        {
            TryAcceptInfeed(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryAcceptInfeed(other);
        }

        private void TryAcceptInfeed(Collider other)
        {
            if (_mode != PackMLMode.Production || _beveragePerPack <= 0 || _infeedMaterials.Count >= _beveragePerPack ||
                other.attachedRigidbody == null)
                return;

            Beverage beverage = other.attachedRigidbody.GetComponent<Beverage>();
            if (beverage == null || !beverage.gameObject.activeInHierarchy ||
                _infeedMaterials.Contains(beverage) || _retainedBottles.Contains(beverage) ||
                LineController == null || !LineController.CanAcceptInfeedMaterial(this, beverage))
                return;

            beverage.Own(this);
            _infeedMaterials.Add(beverage);
            beverage.gameObject.SetActive(false);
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
