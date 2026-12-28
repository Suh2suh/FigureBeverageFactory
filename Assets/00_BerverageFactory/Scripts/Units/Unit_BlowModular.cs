using UnityEngine;
using Cysharp.Threading.Tasks;


namespace FBFactory
{
    /// <summary>
    /// PET Material -> Bottle
    /// </summary>
    public class Unit_BlowModular : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaMaterial("output", _producedProduct);
        }

        public override UnitType UnitType => UnitType.BlowModular;
        public override bool IsProcessing => _isProcessing;

        protected override float ProcessTime => 1.00f;
        protected override float ChangeoverTime => 45f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            if (materialSetup.TryGetMaterials(MaterialType.PET, out var materials))
                _rawPETContainer.SetMaterial(materials[0]);
        }
        [SerializeField] private RawPETContainer _rawPETContainer;
        [SerializeField, ReadOnly] private bool _isProcessing;

        private float _processCompleteTime = 0f;
        private FactoryMaterial _producedProduct = null;

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            return !string.IsNullOrEmpty(productionOrderId) &&
                   _producedProduct != null &&
                   _producedProduct.ProductionOrderId == productionOrderId;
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
            if (_rawPETContainer.TryConsume(out var rawPET))
            {
                RemoveIssue(UnitIssueType.UpstreamUnavailable);

                _producedProduct = Instantiate(rawPET.Prefab, transform.position, Quaternion.identity)
                                   .GetComponent<Beverage>();
                _producedProduct.SetProductionOrderId(LineController.GetCurrentOrder(this)?.OrderId);
                _producedProduct.Own(this);
                _producedProduct.gameObject.SetActive(false);
                SetProcessing(ref _isProcessing, true);
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }


        protected override UniTask OnResetting_PackML()
        {
            _processCompleteTime = 0f;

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

        protected override UniTask OnAborting_PackML()
        {
            return UniTask.CompletedTask;
        }

        protected override UniTask OnClearing_PackML()
        {
            return UniTask.CompletedTask;
        }

    }
}
