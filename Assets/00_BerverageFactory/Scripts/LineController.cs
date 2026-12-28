using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace FBFactory
{
    public class OrderMaterialSetup
    {
        private Dictionary<MaterialType, List<MaterialScriptableObject>> _materialTypeToMaterials;
        private Dictionary<MaterialType, float> _materialTypeToBeverageQuantity;
        private Dictionary<MaterialType, string> _materialTypeToBeverageUnit;

        public void Configure(BOMScriptableObject bom)
        {
            _materialTypeToMaterials = new();
            _materialTypeToBeverageQuantity = new();
            _materialTypeToBeverageUnit = new();
            foreach (var bomComponent in bom.Components)
            {
                MaterialType materialType = bomComponent.Material.MaterialType;
                if (!_materialTypeToMaterials.ContainsKey(materialType))
                {
                    _materialTypeToMaterials[materialType] = new();
                }
                _materialTypeToMaterials[materialType].Add(bomComponent.Material);
                _materialTypeToBeverageQuantity[materialType] = bomComponent.Quantity;
                _materialTypeToBeverageUnit[materialType] = bomComponent.Unit;
            }
        }

        public bool TryGetMaterials(MaterialType materialType, out IReadOnlyList<MaterialScriptableObject> materials)
        {
            bool hasMaterials = _materialTypeToMaterials.ContainsKey(materialType);
            materials = (hasMaterials ? _materialTypeToMaterials[materialType] : null);
            return hasMaterials;
        }

        public float GetBeverageQuantity(MaterialType materialType)
        {
            float quantity = _materialTypeToBeverageQuantity[materialType];
            string beverageUnit = _materialTypeToBeverageUnit[materialType];

            if (beverageUnit == "L")
                return quantity * 1000f;

            return quantity;
        }
    }


    public class LineController : MonoBehaviour
    {
        [FormerlySerializedAs("_units")]
        [SerializeField] private List<ProcessingUnit> _processingUnits = new();
        [SerializeField] private ProductionPath _normalProductionPath;
        [SerializeField] private ProductionPath _figureProductionPath;

        private Dictionary<UnitType, ProcessingUnitData> _unitTypeToProcessingUnitData = new();
        private class ProcessingUnitData
        {
            public ProcessingUnit Unit;
            public ProductionOrderData ProcessingOrder;
            public ProductionOrderData ReservedOrder;
            public ProductionOrderData PendingRouteOrder;
            public ProductionOrderData PendingDrainOrder;
            public int ProcessedQuantity;
            public HashSet<string> CompletedOrderIds = new();
            public string CompletionLogOrderId;
            public PackMLState State => Unit.State;
        }

        private readonly Dictionary<ProcessingUnit, string> _qaTransferBlocks = new();
        private readonly HashSet<string> _drainedOrderIds = new();
        private readonly HashSet<string> _qaBlockedDrainOrderIds = new();
        private List<ProductionOrderData> _orderSequence = new();
        private Dictionary<string, ProductionOrderData> _orderIdToProductionOrderData = new();
        public class ProductionOrderData
        {
            public string OrderId;
            public MESOrderData SourceOrder;
            public int ProducedQuantity;
            private HashSet<UnitType> _usedUnits = new()
            {   // common route for Figure Beverage Factory
                UnitType.BlowModular, UnitType.Filler, UnitType.Capper, UnitType.Inspector_FillingCapping,
                UnitType.Labeler, UnitType.Coder, UnitType.Inspector_LabelingCoding,
                UnitType.Packager, UnitType.Palletizer, UnitType.Stretcher,
            };

            public bool UsesUnit(UnitType unitType)
                => _usedUnits.Contains(unitType);
            public OrderMaterialSetup MaterialSetup { get; private set; }
            public ProductionPath ProductionPath { get; set; }

            public void Configure(BOMScriptableObject bom)
            {
                MaterialSetup = new();
                MaterialSetup.Configure(bom);
                bool hasFigure = MaterialSetup.TryGetMaterials(MaterialType.Figure, out _);
                if (hasFigure)
                {
                    _usedUnits.Add(UnitType.FigureInserter);
                    _usedUnits.Add(UnitType.Inspector_Figure);
                }
            }
        }


        private void Awake()
        {
            // CollectAllUnits();
            InitAllUnits();
        }

        private void OnValidate()
        {
        }

        private void InitAllUnits()
        {
            _unitTypeToProcessingUnitData = new();
            foreach (ProcessingUnit processingUnit in _processingUnits)
            {
                if (_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData existingProcessingUnitData))
                {
                    Debug.Log(($"[LineController] Duplicate UnitType detected: {processingUnit.UnitType}\n" +
                               $"Existing Unit: {existingProcessingUnitData.Unit.name}\n" +
                               $"New Unit: {processingUnit.name}").Color(Color.red));
                }

                processingUnit.SetChangeOverCompleteCallback(OnEndChangeOver);
                processingUnit.SetLineController(this);

                _unitTypeToProcessingUnitData[processingUnit.UnitType] = new()
                {
                    Unit = processingUnit,
                    ProcessingOrder = null
                };
            }
        }


        private void Update()
        {
            MonitorUnits();
        }

        private void MonitorUnits()
        {
            foreach (ProcessingUnitData processingUnitData in _unitTypeToProcessingUnitData.Values)
            {
                TrySetupReservedOrder(processingUnitData);
                TryStartPendingRouteOrder(processingUnitData);
                LogOrderProductionFinished(processingUnitData);

                if (ShouldStopAfterLastOrder(processingUnitData.Unit))
                {
                    StopAfterLastOrder(processingUnitData.Unit);
                    continue;
                }

                TryRetainResidualMaterials(processingUnitData);

                if (CanChangeover(processingUnitData.Unit))
                {
                    RecordCompletedOrder(processingUnitData.Unit);
                    ChangeOverToNextOrder(processingUnitData.Unit.UnitType);
                }
            }

            TryStopAfterFinalLineReconciliation();
        }

        public void ConfigureOrders(IReadOnlyList<MESOrderData> mesOrderDataList)
        {
            if (mesOrderDataList.Count == 0)
            {
                Debug.Log("[LineController] orders from MES is empty".Color(Color.red));
                return;
            }
            Debug.Log("[LineController] Start Parsing Orders from MES...".Color(Color.blue));
            AssignProductionSequence(mesOrderDataList);

            // MES에서 내려온 order데이터를 미리 parsing (unit order 상태를 바로 전환할 수 있게)
            _orderSequence = new();
            _drainedOrderIds.Clear();
            _qaBlockedDrainOrderIds.Clear();
            _orderIdToProductionOrderData.Clear();
            foreach (MESOrderData orderData in mesOrderDataList)
            {
                SetupOrder(orderData);
                _orderSequence.Add(_orderIdToProductionOrderData[orderData.OrderId]);
                if (FbfQaLog.IsEnabled)
                {
                    ProductionPath path = _orderIdToProductionOrderData[orderData.OrderId].ProductionPath;
                    FbfQaLog.Write("order-config", orderData.OrderId, orderData.OrderId,
                        $"sequence={orderData.ProductionSequence} target={orderData.TargetQuantity} sku={orderData.BOM.SkuName} path={path?.Name}");
                    if (path != null)
                    {
                        foreach (LineConnection connection in path.Connections)
                            FbfQaLog.Write("route-config", FbfQaLog.Identify(connection.PrevUnit), orderData.OrderId,
                                $"type={connection.Type} next={FbfQaLog.Identify(connection.NextUnit)} belts={string.Join(",", connection.Conveyers.ConvertAll(belt => FbfQaLog.Identify(belt)))}");
                    }
                }
                Debug.Log($"[LineController] Parsed : Order #{orderData.OrderId} - '{orderData.BOM.SkuName}' / {orderData.TargetQuantity} EA");
            }

            // TODO: v4 - 시작 로직 구체화 (order 간 gap 유동적으로 등)
            // 1. Order Production 시작
            // 1-a. first order에 사용되는 unit들에 대하여, material setup(changeOver)
            Debug.Log($"[LineController] Changing-Over all Units' setting...".Color(Color.blue));
            ProductionOrderData firstProductionOrderData = _orderSequence[0];
            foreach (ProcessingUnit processingUnit in _processingUnits)
            {
                ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];
                processingUnitData.ProcessingOrder = firstProductionOrderData;
                processingUnitData.ProcessedQuantity = 0;
                processingUnitData.CompletionLogOrderId = null;

                if (!firstProductionOrderData.UsesUnit(processingUnit.UnitType))
                    continue;

                processingUnitData.ReservedOrder = firstProductionOrderData;
                processingUnitData.Unit.SetMode(PackMLMode.Production);
                processingUnitData.Unit.SetupMaterial(firstProductionOrderData.MaterialSetup);
            }

            StartConveyersForOrder(firstProductionOrderData);

            // 1-b. 각 Unit의 ChangeOver 완료 시 해당 Unit의 Outgoing Connection을 작동
            Debug.Log($"[LineController] Waiting for first Order Unit setup...".Color(Color.blue));
        }

        private void SetupOrder(MESOrderData orderData)
        {
            ProductionOrderData productionOrderData = new ProductionOrderData
            {
                OrderId = orderData.OrderId,
                SourceOrder = orderData
            };
            productionOrderData.Configure(orderData.BOM);
            productionOrderData.ProductionPath = productionOrderData.MaterialSetup.TryGetMaterials(MaterialType.Figure, out _)
                ? _figureProductionPath
                : _normalProductionPath;
            _orderIdToProductionOrderData[orderData.OrderId] = productionOrderData;
        }

        public ProductionPath GetProductionPath(ProductionOrderData productionOrderData)
        {
            return productionOrderData?.ProductionPath;
        }

        public bool TryGetPrevUnit(ProcessingUnit processingUnit, ProductionOrderData productionOrderData, out ProcessingUnit previousUnit)
        {
            return TryGetConnection(processingUnit, productionOrderData, ConnectionType.Production, true, out previousUnit);
        }

        public bool TryGetNextUnit(ProcessingUnit processingUnit, ProductionOrderData productionOrderData, out ProcessingUnit nextUnit)
        {
            return TryGetConnection(processingUnit, productionOrderData, ConnectionType.Production, false, out nextUnit);
        }

        public bool TryInsertMaterial(ProcessingUnit processingUnit, FactoryMaterial material, ConnectionType connectionType)
        {
            LineConnection connection = FindOutgoingConnection(processingUnit, connectionType);

            if (connection == null)
                return BlockQaTransfer(processingUnit, "no-connection");
            if (connectionType == ConnectionType.Production && !CanProcessMaterial(processingUnit, material))
                return BlockQaTransfer(processingUnit, "unit-state-changeover-or-order");
            if (connectionType == ConnectionType.Production && !CanEnterConnection(material.ProductionOrderId, connection))
                return BlockQaTransfer(processingUnit, "older-order-route-wip");
            if (string.IsNullOrEmpty(material.ProductionOrderId))
                return BlockQaTransfer(processingUnit, "missing-order-id");

            Unit_ConveyerBelt inputConveyer = connection.Conveyers.Count > 0
                ? connection.Conveyers[0]
                : null;

            if (inputConveyer == null)
                return BlockQaTransfer(processingUnit, "missing-input-belt");
            if (inputConveyer.GetCapacityStatus() == CapacityState.Full)
                return BlockQaTransfer(processingUnit, "input-belt-full");

            Quaternion? targetRotation = null;
            if (material is Beverage)
            {
                // Preserve the horizontal heading while restoring the bottle's up axis.
                Vector3 forward = Vector3.ProjectOnPlane(material.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.Cross(material.transform.right, Vector3.up);
                targetRotation = Quaternion.LookRotation(forward, Vector3.up);
            }

            if (inputConveyer.InsertMaterial(material, targetRotation))
            {
                if (FbfQaLog.IsEnabled && _qaTransferBlocks.Remove(processingUnit))
                    FbfQaLog.Write("transfer-unblocked", FbfQaLog.Identify(processingUnit), material.ProductionOrderId, null);
                return true;
            }

            return BlockQaTransfer(processingUnit, "input-insert-denied");
        }

        private bool BlockQaTransfer(ProcessingUnit unit, string reason)
        {
            if (FbfQaLog.IsEnabled && unit != null &&
                (!_qaTransferBlocks.TryGetValue(unit, out string previous) || previous != reason))
            {
                _qaTransferBlocks[unit] = reason;
                FbfQaLog.Write("transfer-blocked", FbfQaLog.Identify(unit), GetCurrentOrder(unit)?.OrderId, reason);
            }
            return false;
        }

        internal void WriteQaSnapshot()
        {
            foreach (ProcessingUnitData unitData in _unitTypeToProcessingUnitData.Values)
                FbfQaLog.Write("snapshot-order", FbfQaLog.Identify(unitData.Unit), unitData.ProcessingOrder?.OrderId,
                    $"processed={unitData.ProcessedQuantity} target={unitData.ProcessingOrder?.SourceOrder.TargetQuantity} reserved={unitData.ReservedOrder?.OrderId} pendingRoute={unitData.PendingRouteOrder?.OrderId} pendingDrain={unitData.PendingDrainOrder?.OrderId}");
        }

        public bool CanAcceptInfeedMaterial(ProcessingUnit processingUnit, FactoryMaterial material)
        {
            return material != null && material.Owner is Unit_ConveyerBelt &&
                   CanProcessMaterial(processingUnit, material);
        }

        public bool CanProcessMaterial(ProcessingUnit processingUnit, FactoryMaterial material)
        {
            if (processingUnit == null || material == null ||
                !_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null)
                return false;

            return processingUnit.State == PackMLState.Execute &&
                   !processingUnit.IsChangingOver &&
                   material.ProductionOrderId == processingUnitData.ProcessingOrder.OrderId;
        }

        public bool TryReleaseInfeedMaterial(ProcessingUnit processingUnit, FactoryMaterial material)
        {
            if (processingUnit == null || material == null || !material.gameObject.activeInHierarchy ||
                material.Owner != processingUnit || string.IsNullOrEmpty(material.ProductionOrderId) ||
                !_orderIdToProductionOrderData.TryGetValue(material.ProductionOrderId, out ProductionOrderData order) ||
                order.ProductionPath == null)
                return false;

            // Only return material to a belt on this order's incoming connection.
            foreach (LineConnection connection in order.ProductionPath.Connections)
            {
                if (connection.NextUnit != processingUnit)
                    continue;

                foreach (Unit_ConveyerBelt belt in connection.Conveyers)
                {
                    if (belt != null && belt.ResumeReleasedInfeed(material, processingUnit))
                        return true;
                }
            }

            return false;
        }

        public IReadOnlyList<LineConnection> GetIncomingConnections(ProcessingUnit processingUnit, ProductionOrderData productionOrderData = null)
        {
            return GetConnections(processingUnit, true, productionOrderData);
        }

        public IReadOnlyList<LineConnection> GetOutgoingConnections(ProcessingUnit processingUnit, ProductionOrderData productionOrderData = null)
        {
            return GetConnections(processingUnit, false, productionOrderData);
        }

        private bool TryGetConnection(ProcessingUnit processingUnit, ProductionOrderData productionOrderData, ConnectionType connectionType, bool isIncoming, out ProcessingUnit connectedUnit)
        {
            ProductionPath productionPath = GetProductionPath(productionOrderData);
            LineConnection lineConnection = productionPath?.Connections.Find(connection =>
                connection.Type == connectionType && (isIncoming ? connection.NextUnit == processingUnit : connection.PrevUnit == processingUnit));

            connectedUnit = lineConnection == null
                ? null
                : isIncoming ? lineConnection.PrevUnit : lineConnection.NextUnit;
            return connectedUnit != null;
        }

        private LineConnection FindOutgoingConnection(ProcessingUnit processingUnit, ConnectionType connectionType)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData))
                return null;

            ProductionPath productionPath = GetProductionPath(processingUnitData.ProcessingOrder);
            return productionPath?.Connections.Find(connection =>
                connection.Type == connectionType && connection.PrevUnit == processingUnit);
        }

        private IReadOnlyList<LineConnection> GetConnections(ProcessingUnit processingUnit, bool isIncoming, ProductionOrderData productionOrderData)
        {
            ProductionPath productionPath = productionOrderData == null ? null : GetProductionPath(productionOrderData);
            List<LineConnection> connections = productionPath == null
                ? new List<LineConnection>()
                : productionPath.Connections.FindAll(connection => isIncoming ? connection.NextUnit == processingUnit : connection.PrevUnit == processingUnit);
            return connections;
        }


        public void OnProductProduced(ProductionOrderData productionOrderData)
        {
            productionOrderData.ProducedQuantity++;
            MES.Instance.OnProduced(productionOrderData.OrderId);
        }

        public void OnFinishedGoodsPalletArrived(string productionOrderId, int beverageCount)
        {
            if (string.IsNullOrEmpty(productionOrderId) || beverageCount <= 0 ||
                !_orderIdToProductionOrderData.TryGetValue(productionOrderId, out ProductionOrderData productionOrderData))
                return;

            productionOrderData.ProducedQuantity += beverageCount;

            for (int i = 0; i < beverageCount; i++)
                MES.Instance.OnProduced(productionOrderId);
        }

        public void OnUnitMaterialProcessed(ProcessingUnit processingUnit, int bottleQuantity)
        {
            if (bottleQuantity <= 0 ||
                !_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null)
                return;

            processingUnitData.ProcessedQuantity += bottleQuantity;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("unit-output", FbfQaLog.Identify(processingUnit), processingUnitData.ProcessingOrder.OrderId,
                    $"quantity={bottleQuantity} total={processingUnitData.ProcessedQuantity}");

            if (processingUnit.UnitType == UnitType.BlowModular)
                MES.Instance.RecordSourceReleased(processingUnitData.ProcessingOrder.OrderId, bottleQuantity);

            if (processingUnit.UnitType == UnitType.BlowModular &&
                IsOrderProductionFinished(processingUnit, processingUnitData.ProcessingOrder) &&
                processingUnit.State == PackMLState.Execute)
            {
                Debug.Log($"[LineController] Order production finished. Stop_PackML requested: Unit={processingUnit.name}, order={processingUnitData.ProcessingOrder.OrderId}, processed={processingUnitData.ProcessedQuantity}");
                processingUnit.Stop_PackML();
            }
        }

        public void OnProductReject(ProductionOrderData productionOrderData)
        {
            MES.Instance.OnRejected(productionOrderData.OrderId);
        }

        public void OnProductReject(string productionOrderId)
        {
            if (!_orderIdToProductionOrderData.TryGetValue(productionOrderId, out ProductionOrderData productionOrderData))
                return;

            OnProductReject(productionOrderData);
        }


        public void ChangeOverToNextOrder(UnitType targetUnitType)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(targetUnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null ||
                processingUnitData.ReservedOrder != null ||
                !CanCompleteCurrentOrder(processingUnitData.Unit))
                return;

            ProductionOrderData nextProductionOrder = GetNextOrderOf(processingUnitData.ProcessingOrder);
            if (nextProductionOrder == null)
                return;

            ProcessingUnit processingUnit = processingUnitData.Unit;
            RecordCompletedOrder(processingUnit);

            // Downstream units may change over progressively. Hold only the source until line drain.
            if (targetUnitType == UnitType.BlowModular && !CanAdvanceAfterLineDrain(processingUnitData.ProcessingOrder))
                return;

            if (!nextProductionOrder.UsesUnit(targetUnitType))
            {
                string completedOrderId = processingUnitData.ProcessingOrder.OrderId;
                processingUnitData.ProcessingOrder = nextProductionOrder;
                processingUnitData.ProcessedQuantity = 0;
                processingUnitData.CompletionLogOrderId = null;
                Debug.Log($"[LineController] Stop_PackML requested for unused Unit: Unit={processingUnit.name}, completedOrder={completedOrderId}, nextOrder={nextProductionOrder.OrderId}");
                processingUnit.Stop_PackML();
                return;
            }

            SetupUnitForOrder(processingUnit, nextProductionOrder);
        }

        private ProductionOrderData GetNextOrderOf(ProductionOrderData currentOrder)
        {
            int currentOrderIndex = _orderSequence.IndexOf(currentOrder);
            int nextOrderIndex = currentOrderIndex + 1;

            return nextOrderIndex < _orderSequence.Count
                ? _orderSequence[nextOrderIndex]
                : null;
        }

        private void SetupUnitForOrder(
            ProcessingUnit processingUnit,
            ProductionOrderData targetOrder)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ReservedOrder != null ||
                !targetOrder.UsesUnit(processingUnit.UnitType))
                return;

            processingUnitData.ReservedOrder = targetOrder;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("order-reserved", FbfQaLog.Identify(processingUnit), targetOrder.OrderId, $"current={processingUnitData.ProcessingOrder?.OrderId}");
            processingUnitData.CompletionLogOrderId = null;
            Debug.Log($"[LineController] Stop_PackML requested: Unit={processingUnit.name}, completedOrder={processingUnitData.ProcessingOrder.OrderId}, nextOrder={targetOrder.OrderId}");
            processingUnit.Stop_PackML();
        }

        private void TrySetupReservedOrder(ProcessingUnitData processingUnitData)
        {
            if (processingUnitData.ReservedOrder == null ||
                processingUnitData.Unit.State != PackMLState.Stopped ||
                processingUnitData.Unit.IsChangingOver)
                return;

            processingUnitData.Unit.SetupMaterial(processingUnitData.ReservedOrder.MaterialSetup);
        }

        public ProductionOrderData GetCurrentOrder(ProcessingUnit processingUnit)
        {
            return processingUnit != null && _unitTypeToProcessingUnitData != null &&
                _unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData)
                ? processingUnitData.ProcessingOrder
                : null;
        }

        public bool IsStarved(ProcessingUnit processingUnit)
        {
            ProductionOrderData currentProductionOrder = GetCurrentOrder(processingUnit);

            if (currentProductionOrder == null)
                return true;

            foreach (LineConnection connection in GetIncomingConnections(processingUnit, currentProductionOrder))
            {
                if (connection.Conveyers.Exists(conveyer =>
                    conveyer.GetCapacityStatus() != CapacityState.Empty))
                    return false;
            }

            return true;
        }

        public bool IsOrderProductionFinished(ProcessingUnit processingUnit, ProductionOrderData productionOrderData)
        {
            if (productionOrderData == null ||
                !_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData))
                return false;

            if (processingUnitData.ProcessingOrder != productionOrderData)
                return false;

            if (!productionOrderData.UsesUnit(processingUnit.UnitType))
                return true;

            if (processingUnit.UnitType == UnitType.BlowModular)
                return processingUnitData.ProcessedQuantity >= productionOrderData.SourceOrder.TargetQuantity;

            return IsPreviousUnitCompleted(processingUnit, productionOrderData.OrderId);
        }

        private bool IsPreviousUnitCompleted(ProcessingUnit processingUnit, string productionOrderId)
        {
            ProductionOrderData currentProductionOrder = GetCurrentOrder(processingUnit);
            if (currentProductionOrder == null ||
                !TryGetPrevUnit(processingUnit, currentProductionOrder, out ProcessingUnit previousUnit))
                return true;

            if (!_unitTypeToProcessingUnitData.TryGetValue(previousUnit.UnitType, out ProcessingUnitData previousUnitData) ||
                !previousUnitData.CompletedOrderIds.Contains(productionOrderId))
                return false;

            return !HasOrderWip(previousUnit, currentProductionOrder.OrderId);
        }

        private bool HasOrderWip(ProcessingUnit processingUnit, string productionOrderId)
        {
            return processingUnit.HasOwnedMaterialWithOrderId(productionOrderId) ||
                   HasMaterialInIncomingConveyersForOrder(processingUnit, productionOrderId);
        }

        private bool HasMaterialInIncomingConveyersForOrder(
            ProcessingUnit processingUnit,
            string productionOrderId)
        {
            if (!_orderIdToProductionOrderData.TryGetValue(productionOrderId, out ProductionOrderData productionOrderData))
                return false;

            foreach (LineConnection connection in GetIncomingConnections(processingUnit, productionOrderData))
            {
                if (connection.Conveyers.Exists(conveyer =>
                    conveyer.HasMaterialWithOrderId(productionOrderId)))
                    return true;
            }

            return false;
        }

        public bool CanChangeover(ProcessingUnit processingUnit)
        {
            if (!CanCompleteCurrentOrder(processingUnit))
                return false;

            ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];

            int currentOrderIndex = _orderSequence.IndexOf(processingUnitData.ProcessingOrder);
            return currentOrderIndex >= 0 && currentOrderIndex + 1 < _orderSequence.Count;
        }

        public void OnEndChangeOver(ProcessingUnit processingUnit)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ReservedOrder == null)
                return;

            ProductionOrderData previousOrder = processingUnitData.ProcessingOrder;
            ProductionOrderData targetOrder = processingUnitData.ReservedOrder;
            processingUnitData.ProcessingOrder = targetOrder;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("order-activated", FbfQaLog.Identify(processingUnit), targetOrder.OrderId, $"previous={previousOrder?.OrderId}");
            processingUnitData.ReservedOrder = null;
            processingUnitData.ProcessedQuantity = 0;

            Debug.Log($"[LineController] {processingUnit.name} ended changeOver for Order ID : {targetOrder.OrderId}");

            if (!CanStartOrderRoute(processingUnit, targetOrder))
            {
                processingUnitData.PendingRouteOrder = targetOrder;
                processingUnitData.PendingDrainOrder = previousOrder;
                if (FbfQaLog.IsEnabled)
                    FbfQaLog.Write("route-pending", FbfQaLog.Identify(processingUnit), targetOrder.OrderId, $"previous={previousOrder?.OrderId}");
                return;
            }

            StartProcessingUnitForOrder(processingUnit, targetOrder);
        }

        private void TryStartPendingRouteOrder(ProcessingUnitData processingUnitData)
        {
            if (processingUnitData.PendingRouteOrder == null ||
                !CanStartOrderRoute(processingUnitData.Unit, processingUnitData.PendingRouteOrder))
                return;

            ProductionOrderData targetOrder = processingUnitData.PendingRouteOrder;
            processingUnitData.PendingRouteOrder = null;
            processingUnitData.PendingDrainOrder = null;
            StartProcessingUnitForOrder(processingUnitData.Unit, targetOrder);
        }

        private void StartProcessingUnitForOrder(
            ProcessingUnit processingUnit,
            ProductionOrderData productionOrderData)
        {
            if (!CanStartOrderRoute(processingUnit, productionOrderData))
                return;

            ApplyConverterDirectionsForOrder(processingUnit, productionOrderData);
            StartProcessingUnit(processingUnit);
            StartOutgoingConveyersForOrder(processingUnit, productionOrderData);
        }

        private void StartProcessingUnit(ProcessingUnit processingUnit)
        {
            if (processingUnit.State == PackMLState.Stopped)
                processingUnit.Reset_PackML();

            if (processingUnit.State == PackMLState.Idle)
                processingUnit.Start_PackML();
        }

        private bool CanCompleteCurrentOrder(ProcessingUnit processingUnit)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null ||
                processingUnitData.ReservedOrder != null ||
                processingUnitData.PendingRouteOrder != null ||
                !IsOrderProductionFinished(processingUnit, processingUnitData.ProcessingOrder) ||
                (processingUnit.State != PackMLState.Execute &&
                 processingUnit.State != PackMLState.Stopped) ||
                processingUnit.IsProcessing ||
                HasIncomingOrderWip(processingUnit, processingUnitData.ProcessingOrder.OrderId))
                return false;

            string productionOrderId = processingUnitData.ProcessingOrder.OrderId;
            if (!IsPreviousUnitCompleted(processingUnit, productionOrderId))
                return false;

            return !processingUnit.HasOwnedMaterialWithOrderId(productionOrderId);
        }

        private bool HasIncomingOrderWip(ProcessingUnit processingUnit, string productionOrderId)
        {
            return HasMaterialInIncomingConveyersForOrder(processingUnit, productionOrderId);
        }

        private void TryRetainResidualMaterials(ProcessingUnitData processingUnitData)
        {
            if (processingUnitData.ProcessingOrder == null ||
                !IsOrderProductionFinished(processingUnitData.Unit, processingUnitData.ProcessingOrder) ||
                !IsPreviousUnitCompleted(processingUnitData.Unit, processingUnitData.ProcessingOrder.OrderId) ||
                HasMaterialInIncomingConveyersForOrder(processingUnitData.Unit, processingUnitData.ProcessingOrder.OrderId))
                return;

            string productionOrderId = processingUnitData.ProcessingOrder.OrderId;
            int retainedBottleCount = 0;
            switch (processingUnitData.Unit)
            {
                case Unit_Packager packager:
                    int retainedBottleCountBefore = CountRetainedBottles(packager, productionOrderId);
                    packager.TryRetainResidualMaterialsForOrder(productionOrderId);
                    retainedBottleCount = CountRetainedBottles(packager, productionOrderId) - retainedBottleCountBefore;
                    break;
                case Unit_Palletizer palletizer:
                    int retainedBottleEquivalentBefore = CountRetainedBottleEquivalent(palletizer, productionOrderId);
                    palletizer.TryRetainResidualMaterialsForOrder(productionOrderId);
                    retainedBottleCount = CountRetainedBottleEquivalent(palletizer, productionOrderId) - retainedBottleEquivalentBefore;
                    break;
            }

            if (retainedBottleCount > 0)
                MES.Instance.RecordRetained(productionOrderId, retainedBottleCount);
        }

        private int CountRetainedBottles(Unit_Packager packager, string productionOrderId)
        {
            int retainedBottleCount = 0;
            foreach (Beverage beverage in packager.RetainedBottles)
                if (beverage.ProductionOrderId == productionOrderId)
                    retainedBottleCount++;

            return retainedBottleCount;
        }

        private int CountRetainedBottleEquivalent(Unit_Palletizer palletizer, string productionOrderId)
        {
            int retainedBottleEquivalent = 0;
            foreach (BeveragePack beveragePack in palletizer.RetainedPacks)
                if (beveragePack.ProductionOrderId == productionOrderId)
                    retainedBottleEquivalent += beveragePack.BeverageCount;

            return retainedBottleEquivalent;
        }

        private void RecordCompletedOrder(ProcessingUnit processingUnit)
        {
            if (!_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null)
                return;

            processingUnitData.CompletedOrderIds.Add(processingUnitData.ProcessingOrder.OrderId);
        }

        private bool ShouldStopAfterLastOrder(ProcessingUnit processingUnit)
        {
            if (processingUnit.State != PackMLState.Execute ||
                !CanCompleteCurrentOrder(processingUnit))
                return false;

            ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];
            int currentOrderIndex = _orderSequence.IndexOf(processingUnitData.ProcessingOrder);
            return currentOrderIndex == _orderSequence.Count - 1;
        }

        private void TryStopAfterFinalLineReconciliation()
        {
            ProductionOrderData finalOrder = _orderSequence.Count > 0
                ? _orderSequence[_orderSequence.Count - 1]
                : null;

            if (finalOrder == null ||
                HasWipForOrdersThroughFinishedGoods(finalOrder) ||
                !AreAllOrdersCompleteAndReconciled())
                return;

            StopAllProductionConveyers();
        }

        private bool AreAllOrdersCompleteAndReconciled()
        {
            foreach (ProductionOrderData productionOrderData in _orderSequence)
            {
                if (MES.Instance.GetSourceReleasedCount(productionOrderData.OrderId) < productionOrderData.SourceOrder.TargetQuantity ||
                    !AreRequiredUnitsComplete(productionOrderData) ||
                    MES.Instance.EvaluateQuantityMismatchAfterDrain(productionOrderData.OrderId))
                    return false;
            }

            return true;
        }

        private bool CanAdvanceAfterLineDrain(ProductionOrderData productionOrder)
        {
            if (_drainedOrderIds.Contains(productionOrder.OrderId))
                return true;

            if (!_unitTypeToProcessingUnitData.TryGetValue(UnitType.BlowModular, out ProcessingUnitData source) ||
                source.ProcessingOrder != productionOrder || source.Unit.State != PackMLState.Stopped ||
                source.Unit.IsProcessing)
                return BlockLineDrain(productionOrder, "source-not-stopped");

            if (MES.Instance.GetSourceReleasedCount(productionOrder.OrderId) < productionOrder.SourceOrder.TargetQuantity ||
                !AreRequiredUnitsComplete(productionOrder))
                return BlockLineDrain(productionOrder, "units-not-complete");

            foreach (ProcessingUnitData unitData in _unitTypeToProcessingUnitData.Values)
            {
                if ((unitData.ProcessingOrder == productionOrder && unitData.Unit.IsProcessing) ||
                    unitData.Unit.HasOwnedMaterialWithOrderId(productionOrder.OrderId))
                    return BlockLineDrain(productionOrder, "unit-wip");
            }

            if (productionOrder.ProductionPath == null)
                return BlockLineDrain(productionOrder, "missing-path");

            foreach (LineConnection connection in productionOrder.ProductionPath.Connections)
            {
                if (connection.Type == ConnectionType.Production &&
                    connection.Conveyers.Exists(belt => belt.HasMaterialWithOrderId(productionOrder.OrderId)))
                    return BlockLineDrain(productionOrder, "conveyor-wip");
            }

            if (MES.Instance.EvaluateQuantityMismatchAfterDrain(productionOrder.OrderId))
                return BlockLineDrain(productionOrder, "quantity-mismatch");

            _drainedOrderIds.Add(productionOrder.OrderId);
            if (_qaBlockedDrainOrderIds.Remove(productionOrder.OrderId))
                FbfQaLog.Write("order-drain-unblocked", nameof(LineController), productionOrder.OrderId, "next-order-allowed");
            return true;
        }

        private bool BlockLineDrain(ProductionOrderData productionOrder, string reason)
        {
            if (FbfQaLog.IsEnabled && _qaBlockedDrainOrderIds.Add(productionOrder.OrderId))
                FbfQaLog.Write("order-drain-blocked", nameof(LineController), productionOrder.OrderId, reason);
            return false;
        }

        private bool AreRequiredUnitsComplete(ProductionOrderData finalOrder)
        {
            foreach (ProcessingUnitData processingUnitData in _unitTypeToProcessingUnitData.Values)
            {
                if (!finalOrder.UsesUnit(processingUnitData.Unit.UnitType))
                    continue;

                if (!processingUnitData.CompletedOrderIds.Contains(finalOrder.OrderId))
                    return false;
            }

            return true;
        }

        private bool HasWipForOrdersThroughFinishedGoods(ProductionOrderData finalOrder)
        {
            foreach (ProductionOrderData productionOrderData in _orderSequence)
            {
                if (productionOrderData.ProductionPath == null)
                    continue;

                foreach (LineConnection connection in productionOrderData.ProductionPath.Connections)
                {
                    if (connection.Type != ConnectionType.Production)
                        continue;

                    foreach (Unit_ConveyerBelt conveyer in connection.Conveyers)
                    {
                        if (conveyer.HasMaterialWithOrderId(productionOrderData.OrderId))
                            return true;
                    }
                }
            }

            return false;
        }

        private void StopAfterLastOrder(ProcessingUnit processingUnit)
        {
            ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];
            RecordCompletedOrder(processingUnit);
            Debug.Log($"[LineController] Stop_PackML requested after final Order: Unit={processingUnit.name}, order={processingUnitData.ProcessingOrder.OrderId}");
            processingUnit.Stop_PackML();

        }

        private void StopAllProductionConveyers()
        {
            HashSet<Unit_ConveyerBelt> conveyers = new();
            foreach (ProductionOrderData productionOrderData in _orderSequence)
            {
                if (productionOrderData.ProductionPath == null)
                    continue;

                foreach (LineConnection connection in productionOrderData.ProductionPath.Connections)
                {
                    if (connection.Type != ConnectionType.Production)
                        continue;

                    foreach (Unit_ConveyerBelt conveyer in connection.Conveyers)
                        conveyers.Add(conveyer);
                }
            }

            foreach (Unit_ConveyerBelt conveyer in conveyers)
            {
                if (conveyer.State == PackMLState.Execute)
                    conveyer.Stop_PackML();
            }
        }

        private void LogOrderProductionFinished(ProcessingUnitData processingUnitData)
        {
            if (processingUnitData.ProcessingOrder == null ||
                processingUnitData.Unit.IsProcessing ||
                !IsOrderProductionFinished(processingUnitData.Unit, processingUnitData.ProcessingOrder) ||
                processingUnitData.CompletionLogOrderId == processingUnitData.ProcessingOrder.OrderId)
                return;

            processingUnitData.CompletionLogOrderId = processingUnitData.ProcessingOrder.OrderId;
            Debug.Log($"[LineController] Unit Order production finished: Unit={processingUnitData.Unit.name}, order={processingUnitData.ProcessingOrder.OrderId}, processed={processingUnitData.ProcessedQuantity}/{processingUnitData.ProcessingOrder.SourceOrder.TargetQuantity}");
        }


        private bool TryGetUnit(UnitType unitType, out ProcessingUnit processingUnit)
        {
            bool hasUnit = _unitTypeToProcessingUnitData.TryGetValue(unitType, out ProcessingUnitData processingUnitData);
            processingUnit = hasUnit ? processingUnitData.Unit : null;
            return hasUnit;
        }

        private bool TryGetUnit<T>(UnitType unitType, out T processingUnit) where T : ProcessingUnit
        {
            bool hasUnit = _unitTypeToProcessingUnitData.TryGetValue(unitType, out ProcessingUnitData processingUnitData);
            processingUnit = hasUnit ? processingUnitData.Unit as T : null;
            return hasUnit;
        }

        protected virtual void AssignProductionSequence(IReadOnlyList<MESOrderData> orderDataList)
        {
            for (int sequence = 0; sequence < orderDataList.Count; sequence++)
                orderDataList[sequence].ProductionSequence = sequence;
        }

        private void StartOutgoingConveyersForOrder(
            ProcessingUnit upstreamProcessingUnit,
            ProductionOrderData productionOrderData)
        {
            ProductionPath productionPath = GetProductionPath(productionOrderData);

            if (productionPath == null)
                return;

            foreach (LineConnection connection in productionPath.Connections)
            {
                if (connection.PrevUnit != upstreamProcessingUnit)
                    continue;

                StartConveyersInConnection(connection);
            }
        }

        private void StartConveyersForOrder(ProductionOrderData productionOrderData)
        {
            ProductionPath productionPath = GetProductionPath(productionOrderData);

            if (productionPath == null)
                return;

            foreach (LineConnection connection in productionPath.Connections)
            {
                StartConveyersInConnection(connection);
                ApplyConverterDirections(connection);
            }
        }

        private void StopOutgoingConveyersForOrder(
            ProcessingUnit upstreamProcessingUnit,
            ProductionOrderData productionOrderData)
        {
            ProductionPath productionPath = GetProductionPath(productionOrderData);

            if (productionPath == null)
                return;

            HashSet<Unit_ConveyerBelt> stoppedConveyers = new();

            foreach (LineConnection connection in productionPath.Connections)
            {
                if (connection.PrevUnit != upstreamProcessingUnit)
                    continue;

                foreach (Unit_ConveyerBelt conveyer in connection.Conveyers)
                {
                    if (!stoppedConveyers.Add(conveyer))
                        continue;

                    if (conveyer.State == PackMLState.Execute)
                        conveyer.Stop_PackML();
                }
            }
        }

        private void StartConveyersInConnection(LineConnection connection)
        {
            foreach (Unit_ConveyerBelt conveyer in connection.Conveyers)
            {
                conveyer.Reset_PackML();
                conveyer.Start_PackML();
            }
        }

        private void ApplyConverterDirectionsForOrder(
            ProcessingUnit upstreamProcessingUnit,
            ProductionOrderData productionOrderData)
        {
            foreach (LineConnection connection in GetOutgoingConnections(upstreamProcessingUnit, productionOrderData))
                ApplyConverterDirections(connection);
        }

        private void ApplyConverterDirections(LineConnection connection)
        {
            foreach (ConverterDirectionSetting converterDirectionSetting in connection.ConverterDirections)
            {
                converterDirectionSetting.Converter.SetMoveDirection(converterDirectionSetting.LocalDirection);
            }
        }

        private bool CanEnterConnection(string productionOrderId, LineConnection targetConnection)
        {
            if (!_orderIdToProductionOrderData.TryGetValue(productionOrderId, out ProductionOrderData targetOrder))
                return false;

            foreach (ProductionOrderData olderOrder in GetOlderOrders(targetOrder))
            {
                foreach (LineConnection sharedConnection in GetSharedConnections(olderOrder.ProductionPath, targetConnection))
                {
                    if (HasOrderMaterialThatCanReachConnection(olderOrder, sharedConnection))
                        return false;
                }
            }

            return true;
        }

        private bool CanStartOrderRoute(ProcessingUnit processingUnit, ProductionOrderData productionOrderData)
        {
            foreach (LineConnection connection in GetOutgoingConnections(processingUnit, productionOrderData))
            {
                if (!CanEnterConnection(productionOrderData.OrderId, connection))
                    return false;
            }

            return true;
        }

        private IEnumerable<ProductionOrderData> GetOlderOrders(ProductionOrderData currentOrder)
        {
            int currentOrderIndex = _orderSequence.IndexOf(currentOrder);
            for (int orderIndex = 0; orderIndex < currentOrderIndex; orderIndex++)
                yield return _orderSequence[orderIndex];
        }

        private IEnumerable<LineConnection> GetSharedConnections(ProductionPath previousPath, LineConnection targetConnection)
        {
            if (previousPath == null || targetConnection == null || targetConnection.Conveyers.Count == 0)
                yield break;

            foreach (LineConnection connection in previousPath.Connections)
            {
                if (connection.Type == ConnectionType.Production &&
                    connection.Conveyers.Exists(conveyer => targetConnection.Conveyers.Contains(conveyer)))
                    yield return connection;
            }
        }

        private bool HasOrderMaterialThatCanReachConnection(
            ProductionOrderData productionOrderData,
            LineConnection targetConnection)
        {
            if (productionOrderData?.ProductionPath == null)
                return false;

            int targetConnectionIndex = productionOrderData.ProductionPath.Connections.IndexOf(targetConnection);
            if (targetConnectionIndex < 0)
                return false;

            for (int index = 0; index <= targetConnectionIndex; index++)
            {
                LineConnection connection = productionOrderData.ProductionPath.Connections[index];

                if (connection.Type != ConnectionType.Production)
                    continue;

                if (connection.Conveyers.Exists(conveyer => conveyer.HasMaterialWithOrderId(productionOrderData.OrderId)))
                    return true;

                if (connection.PrevUnit != null &&
                    connection.PrevUnit.HasOwnedMaterialWithOrderId(productionOrderData.OrderId))
                    return true;
            }

            return !IsOrderCompletedAtUnit(targetConnection.PrevUnit, productionOrderData.OrderId);
        }

        private bool IsOrderCompletedAtUnit(ProcessingUnit processingUnit, string productionOrderId)
        {
            return processingUnit != null &&
                _unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) &&
                processingUnitData.CompletedOrderIds.Contains(productionOrderId);
        }

        private bool HasOrderMaterialBeforeConverter(
            ProcessingUnit upstreamProcessingUnit,
            ProductionOrderData productionOrderData)
        {
            if (productionOrderData == null)
                return false;

            foreach (LineConnection connection in GetOutgoingConnections(upstreamProcessingUnit, productionOrderData))
            {
                int converterIndex = -1;

                for (int index = 0; index < connection.Conveyers.Count; index++)
                {
                    if (connection.Conveyers[index] is ConverterConveyer)
                    {
                        converterIndex = index;
                        break;
                    }
                }

                if (converterIndex < 0)
                    continue;

                for (int index = 0; index <= converterIndex; index++)
                {
                    if (connection.Conveyers[index].HasMaterialWithOrderId(productionOrderData.OrderId))
                        return true;
                }
            }

            return false;
        }


        #region Utility
            public void CollectAllProcessingUnits()
            {
                _processingUnits.Clear();

                foreach (ProcessingUnit processingUnit in FindObjectsByType<ProcessingUnit>(FindObjectsInactive.Exclude))
                {
                    _processingUnits.Add(processingUnit);
                }
            }

        #endregion

    }
}
