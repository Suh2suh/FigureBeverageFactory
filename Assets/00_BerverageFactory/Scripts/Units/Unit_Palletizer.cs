using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_Palletizer : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("output", _producedProduct);
            WriteQaQueue("retained", _retainedPacks);
        }

        public override UnitType UnitType => UnitType.Palletizer;
        public override bool IsProcessing => _isProcessing;

        protected override float ProcessTime => 10.0f;
        protected override float ChangeoverTime => 30f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            // TODO: materialSetup 기반으로 Palletizer 재료를 설정한다.
        }
        [SerializeField, ReadOnly] private bool _isProcessing;
        [SerializeField] private int _packPerPallet = 8;
        [SerializeField] private GameObject _beveragePalletPrefab;

        private readonly List<BeveragePack> _infeedMaterials = new();
        private readonly List<BeveragePack> _retainedPacks = new();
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
                LineController.OnUnitMaterialProcessed(this, ((BeveragePallet)_producedProduct).BeverageCount);
                _producedProduct = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            bool hasEnoughMaterials = (_infeedMaterials.Count >= _packPerPallet);
            if (hasEnoughMaterials)
            {
                List<BeveragePack> candidateMaterials = _infeedMaterials.GetRange(0, _packPerPallet);
                foreach (BeveragePack beveragePack in candidateMaterials)
                {
                    if (!LineController.CanProcessMaterial(this, beveragePack))
                        return;
                }

                RemoveIssue(UnitIssueType.UpstreamUnavailable);

                var package = Palletize(candidateMaterials);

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

        private BeveragePallet Palletize(List<BeveragePack> materials)
        {
            if (materials == null || materials.Count < _packPerPallet)
                return null;

            BeveragePack firstPack = materials[0];
            if (firstPack == null || string.IsNullOrEmpty(firstPack.ProductionOrderId))
                return null;

            string productionOrderId = firstPack.ProductionOrderId;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i] != null && materials[i].ProductionOrderId == productionOrderId)
                    continue;

                Debug.LogError($"[Unit_Palletizer] Mixed ProductionOrderId detected while palletizing at {name}.");
                return null;
            }

            if (_beveragePalletPrefab == null)
                return null;

            BeveragePallet beveragePallet = Instantiate(_beveragePalletPrefab, transform.position, Quaternion.identity)
                .GetComponent<BeveragePallet>();
            if (beveragePallet == null)
                return null;
            beveragePallet.SetProductionOrderId(productionOrderId);
            beveragePallet.Own(this);
            for (int i = 0; i < _packPerPallet; i++)
            {
                BeveragePack beveragePack = materials[i];
                beveragePallet.AddToPallet(beveragePack);

                _infeedMaterials.RemoveAt(0);
                if (FbfQaLog.IsEnabled)
                    FbfQaLog.MaterialEvent("material-palletized", beveragePack, $"into={FbfQaLog.Identify(beveragePallet)}");
                Destroy(beveragePack.gameObject);
            }
            return beveragePallet;
        }

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            if (_producedProduct != null &&
                _producedProduct.ProductionOrderId == productionOrderId)
                return true;

            foreach (BeveragePack beveragePack in _infeedMaterials)
            {
                if (beveragePack != null && beveragePack.ProductionOrderId == productionOrderId)
                    return true;
            }

            return false;
        }

        public IReadOnlyList<BeveragePack> RetainedPacks => _retainedPacks;

        public void TryRetainResidualMaterialsForOrder(string productionOrderId)
        {
            if (_isProcessing || _producedProduct != null ||
                _infeedMaterials.Count <= 0 || _infeedMaterials.Count >= _packPerPallet)
                return;

            for (int index = _infeedMaterials.Count - 1; index >= 0; index--)
            {
                BeveragePack beveragePack = _infeedMaterials[index];
                if (beveragePack == null || beveragePack.ProductionOrderId != productionOrderId)
                    continue;

                _retainedPacks.Add(beveragePack);
                if (FbfQaLog.IsEnabled)
                    FbfQaLog.MaterialEvent("material-retained", beveragePack, $"unit={FbfQaLog.Identify(this)}");
                _infeedMaterials.RemoveAt(index);
                beveragePack.gameObject.SetActive(false);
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
            if (_mode != PackMLMode.Production || _packPerPallet <= 0 || _infeedMaterials.Count >= _packPerPallet ||
                other.attachedRigidbody == null)
                return;

            BeveragePack beveragePack = other.attachedRigidbody.GetComponent<BeveragePack>();
            if (beveragePack == null || !beveragePack.gameObject.activeInHierarchy ||
                _infeedMaterials.Contains(beveragePack) || _retainedPacks.Contains(beveragePack) ||
                LineController == null || !LineController.CanAcceptInfeedMaterial(this, beveragePack))
                return;

            beveragePack.Own(this);
            _infeedMaterials.Add(beveragePack);
            beveragePack.gameObject.SetActive(false);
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
