using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace FBFactory
{
    public class Unit_Packager : ProcessingUnit
    {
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
                LineController.OnUnitMaterialProcessed(this, ((BeveragePack)_producedProduct).BeverageCount);
                _producedProduct = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            bool hasEnoughMaterials = (_infeedMaterials.Count >= _beveragePerPack);
            if (hasEnoughMaterials)
            {
                RemoveIssue(UnitIssueType.UpstreamUnavailable);

                var package = Package(_infeedMaterials.GetRange(0, _beveragePerPack));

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

        private BeveragePack Package(List<Beverage> materials)
        {
            if (materials.Count < _beveragePerPack)
                return null;

            string productionOrderId = materials[0].ProductionOrderId;
            for (int i = 1; i < materials.Count; i++)
            {
                if (materials[i].ProductionOrderId == productionOrderId)
                    continue;

                Debug.LogError($"[Unit_Packager] Mixed ProductionOrderId detected while packaging at {name}.");
                return null;
            }

            var beveragePack = Instantiate(_beveragePackPrefab, transform.position, Quaternion.identity)
                   .GetComponent<BeveragePack>();
            beveragePack.SetProductionOrderId(productionOrderId);
            beveragePack.Own(this);
            for (int i = 0; i < _beveragePerPack; i++)
            {
                Beverage beverage = materials[i];
                beveragePack.AddToPack(beverage);

                _infeedMaterials.Remove(beverage);
                Destroy(beverage.gameObject);
            }
            return beveragePack;
        }


        private void OnTriggerEnter(Collider other)
        {
            Beverage beverage = other.GetComponentInChildren<Beverage>();

            if (beverage != null && !_infeedMaterials.Contains(beverage))
            {
                _infeedMaterials.Add(beverage);
            }
        }


        private void OnTriggerExit(Collider other)
        {
            Beverage beverage = other.GetComponentInChildren<Beverage>();

            if (beverage != null)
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
