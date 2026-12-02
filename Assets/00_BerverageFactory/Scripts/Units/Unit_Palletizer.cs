using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_Palletizer : ProcessingUnit
    {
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
        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct;


        protected override void ExecuteProduction()
        {
            // 가공 중일 시 대기
            if (_isProcessing)
            {
                if (Time.time >= _processCompleteTime)
                    _isProcessing = false;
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
                RemoveIssue(UnitIssueType.UpstreamUnavailable);

                var package = Palletize(_infeedMaterials.GetRange(0, _packPerPallet));

                if (package == null)
                    return;

                _producedProduct = package;
                _producedProduct.gameObject.SetActive(false);
                _isProcessing = true;
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private BeveragePallet Palletize(List<BeveragePack> materials)
        {
            if (materials.Count < _packPerPallet)
                return null;

            string productionOrderId = materials[0].ProductionOrderId;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i].ProductionOrderId == productionOrderId)
                    continue;

                Debug.LogError($"[Unit_Palletizer] Mixed ProductionOrderId detected while palletizing at {name}.");
                return null;
            }

            BeveragePallet beveragePallet = Instantiate(_beveragePalletPrefab, transform.position, Quaternion.identity)
                .GetComponent<BeveragePallet>();
            beveragePallet.SetProductionOrderId(productionOrderId);
            beveragePallet.Own(this);
            for (int i = 0; i < _packPerPallet; i++)
            {
                BeveragePack beveragePack = materials[i];
                beveragePallet.AddToPallet(beveragePack);

                _infeedMaterials.RemoveAt(0);
                Destroy(beveragePack.gameObject);
            }
            return beveragePallet;
        }

        private void OnTriggerEnter(Collider other)
        {
            BeveragePack beveragePack = other.GetComponentInChildren<BeveragePack>();

            if (beveragePack != null && !_infeedMaterials.Contains(beveragePack))
            {
                _infeedMaterials.Add(beveragePack);
            }
        }


        private void OnTriggerExit(Collider other)
        {
            BeveragePack beveragePack = other.GetComponentInChildren<BeveragePack>();

            if (beveragePack != null)
                _infeedMaterials.Remove(beveragePack);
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
            _isProcessing = false;
            await UniTask.Yield(PlayerLoopTiming.Update);
        }
    }
}
