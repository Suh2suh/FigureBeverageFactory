using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;


namespace FBFactory
{
    /// <summary>
    /// Label - material id 확인
    /// Code - 생산일자/유통기한 확인
    /// </summary>
    public class Unit_Inspector_LabelingCoding : ProcessingUnit
    {
        public override UnitType UnitType => UnitType.Inspector_LabelingCoding;
        public override bool IsProcessing => _isProcessing;

        [SerializeField] private MaterialScriptableObject _labelMaterial;
        protected override float ProcessTime => 0.67f;
        protected override float ChangeoverTime => 5f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            if (materialSetup.TryGetMaterials(MaterialType.Label, out var materials))
                _labelMaterial = materials[0];
        }
        [SerializeField, ReadOnly] private bool _isProcessing;
        [SerializeField] private Transform _point_bottleDiscard;

        private List<Beverage> _infeedMaterials = new();
        private float _processCompleteTime = 0f;
        private (Beverage bottle, bool pass) _inspection;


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
            if (_inspection.bottle != null)
            {
                if (_inspection.pass)
                {
                    if (!LineController.TryInsertMaterial(this, _inspection.bottle, ConnectionType.Production))
                    {
                        AddIssue(UnitIssueType.DownstreamUnavailable);
                        return;
                    }
                    RemoveIssue(UnitIssueType.DownstreamUnavailable);
                    LineController.OnUnitMaterialProcessed(this, 1);
                }
                else
                {
                    _inspection.bottle.gameObject.SetActive(true);
                    _inspection.bottle.Rigidbody.position = _point_bottleDiscard.position;
                    LineController.OnProductReject(_inspection.bottle.ProductionOrderId);
                }
                _inspection.bottle = null;

                if (!CanContinueProduction())
                    return;
            }

            // 다음 제품 가공 시작
            Beverage bottle = (_infeedMaterials.Count > 0 ? _infeedMaterials[0] : null);
            if (bottle)
            {
                RemoveIssue(UnitIssueType.UpstreamUnavailable);
                _infeedMaterials.Remove(bottle);

                bool pass = Inspect(bottle);
                _inspection = (bottle, pass);

                _inspection.bottle = bottle;
                _inspection.bottle.gameObject.SetActive(false);
                _isProcessing = true;
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private bool Inspect(Beverage bottle)
        {
            if (bottle.Label != _labelMaterial.Material)
                return false;
            if (bottle.Code == string.Empty) // TODO: 추후 version에서 detailize - v1에서 욕심 X
                return false;

            return true;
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
