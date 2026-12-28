using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_Stretcher : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("output", _producedProduct);
        }

        public override UnitType UnitType => UnitType.Stretcher;
        public override bool IsProcessing => _isProcessing;

        protected override float ProcessTime => 8.0f;
        protected override float ChangeoverTime => 10f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            // TODO: materialSetup 기반으로 Stretcher 재료를 설정한다.
        }
        [SerializeField, ReadOnly] private bool _isProcessing;

        private readonly List<BeveragePallet> _infeedMaterials = new();
        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct;

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            if (string.IsNullOrEmpty(productionOrderId))
                return false;

            if (_producedProduct != null && _producedProduct.ProductionOrderId == productionOrderId)
                return true;

            foreach (BeveragePallet beveragePallet in _infeedMaterials)
            {
                if (beveragePallet != null && beveragePallet.ProductionOrderId == productionOrderId)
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
                BeveragePallet finishedPallet = (BeveragePallet)_producedProduct;
                LineController.OnUnitMaterialProcessed(this, finishedPallet.BeverageCount);
                _producedProduct = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            BeveragePallet pallet = (_infeedMaterials.Count > 0 ? _infeedMaterials[0] : null);
            if (pallet)
            {
                if (!LineController.CanProcessMaterial(this, pallet))
                    return;

                RemoveIssue(UnitIssueType.UpstreamUnavailable);
                _infeedMaterials.Remove(pallet);

                Stretch(pallet);

                _producedProduct = pallet;
                _producedProduct.gameObject.SetActive(false);
                SetProcessing(ref _isProcessing, true);
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private void Stretch(BeveragePallet pallet)
        {
            pallet.Own(this);
            pallet.SetStretched();
        }


        private void OnTriggerEnter(Collider other)
        {
            BeveragePallet beveragePallet = other.GetComponentInChildren<BeveragePallet>();

            if (beveragePallet != null && !_infeedMaterials.Contains(beveragePallet))
            {
                _infeedMaterials.Add(beveragePallet);
            }
        }


        private void OnTriggerExit(Collider other)
        {
            BeveragePallet beveragePallet = other.GetComponentInChildren<BeveragePallet>();

            if (beveragePallet != null)
                _infeedMaterials.Remove(beveragePallet);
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
