using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;


namespace FBFactory
{
    public class Unit_Inspector_Figure : ProcessingUnit
    {
        internal override void WriteQaMaterials()
        {
            WriteQaQueue("infeed", _infeedMaterials);
            WriteQaMaterial("inspection", _inspection.bottle);
        }

        public override UnitType UnitType => UnitType.Inspector_Figure;
        public override bool IsProcessing => _isProcessing;

        enum FigureInspectionResult
        {
            Pass,
            Fail_NoFigure,       // 피규어 없음
            Fail_Incorrect,  // 레시피와 다른 피규어 - TODO : 추후 version에서 RobotArm연결 시 사용
        }

        [SerializeField, ReadOnly] private MaterialScriptableObject _figureMaterial;
        protected override float ProcessTime => 0.90f;
        protected override float ChangeoverTime => 5f;

        protected override void OnSetupMaterial(OrderMaterialSetup materialSetup)
        {
            if (materialSetup.TryGetMaterials(MaterialType.Figure, out var materials))
                _figureMaterial = materials[0];
        }
        [SerializeField, ReadOnly] private bool _isProcessing;
        [SerializeField] private Transform _point_bottleDiscard;

        private List<Beverage> _infeedMaterials = new();
        private float _processCompleteTime = 0f;
        private (Beverage bottle, FigureInspectionResult result) _inspection;

        public override bool HasOwnedMaterialWithOrderId(string productionOrderId)
        {
            if (_inspection.bottle != null &&
                _inspection.bottle.ProductionOrderId == productionOrderId)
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
            if (_inspection.bottle != null)
            {
                switch (_inspection.result)
                {
                    case FigureInspectionResult.Pass:
                    {
                        if (!LineController.TryInsertMaterial(this, _inspection.bottle, ConnectionType.Production))
                        {
                            AddIssue(UnitIssueType.DownstreamUnavailable);
                            return;
                        }
                        RemoveIssue(UnitIssueType.DownstreamUnavailable);
                        LineController.OnUnitMaterialProcessed(this, 1);
                    }
                    break;
                    case FigureInspectionResult.Fail_NoFigure:
                    {
                        _inspection.bottle.gameObject.SetActive(true);
                        _inspection.bottle.Rigidbody.position = _point_bottleDiscard.position;
                        if (FbfQaLog.IsEnabled)
                            FbfQaLog.MaterialEvent("inspection-failure", _inspection.bottle, $"unit={FbfQaLog.Identify(this)} result={_inspection.result}");
                        LineController.OnProductReject(_inspection.bottle.ProductionOrderId);
                    }
                    break;
                    case FigureInspectionResult.Fail_Incorrect:
                    {
                        _inspection.bottle.gameObject.SetActive(true);
                        _inspection.bottle.Rigidbody.position = _point_bottleDiscard.position;
                        if (FbfQaLog.IsEnabled)
                            FbfQaLog.MaterialEvent("inspection-failure", _inspection.bottle, $"unit={FbfQaLog.Identify(this)} result={_inspection.result}");
                        LineController.OnProductReject(_inspection.bottle.ProductionOrderId);
                    }
                    break;
                }
                _inspection.bottle = null;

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

                FigureInspectionResult inspectionResult = Inspect(bottle);
                _inspection = (bottle, inspectionResult);

                _inspection.bottle = bottle;
                _inspection.bottle.gameObject.SetActive(false);
                SetProcessing(ref _isProcessing, true);
                _processCompleteTime = Time.time + ProcessTime;
            }
            else
            {
                AddIssue(UnitIssueType.UpstreamUnavailable);
            }
        }

        private FigureInspectionResult Inspect(Beverage bottle)
        {
            if (bottle.Figure == null)
            {
                return FigureInspectionResult.Fail_NoFigure;
            }
            if (bottle.Figure != _figureMaterial)
            {
                return FigureInspectionResult.Fail_Incorrect;
            }

            return FigureInspectionResult.Pass;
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
