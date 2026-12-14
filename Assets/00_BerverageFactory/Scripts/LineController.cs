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
            public string CompletionLogOrderId;
            public PackMLState State => Unit.State;
        }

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
                TryStartPendingRouteOrder(processingUnitData);
                LogOrderProductionFinished(processingUnitData);

                if (ShouldStopAfterLastOrder(processingUnitData.Unit))
                {
                    StopAfterLastOrder(processingUnitData.Unit);
                    continue;
                }

                if (CanChangeover(processingUnitData.Unit))
                    ChangeOverToNextOrder(processingUnitData.Unit.UnitType);
            }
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
            _orderIdToProductionOrderData.Clear();
            foreach (MESOrderData orderData in mesOrderDataList)
            {
                SetupOrder(orderData);
                _orderSequence.Add(_orderIdToProductionOrderData[orderData.OrderId]);
                Debug.Log($"[LineController] Parsed : Order #{orderData.OrderId} - '{orderData.BOM.SkuName}' / {orderData.TargetQuantity} EA");
            }

            // TODO: v4 - 시작 로직 구체화 (order 간 gap 유동적으로 등)
            // 1. Order Production 시작
            // 1-a. first order에 사용되는 unit들에 대하여, material setup(changeOver)
            Debug.Log($"[LineController] Changing-Over all Units' setting...".Color(Color.blue));
            ProductionOrderData firstProductionOrderData = _orderSequence[0];
            foreach (ProcessingUnit processingUnit in _processingUnits)
            {
                if (!firstProductionOrderData.UsesUnit(processingUnit.UnitType))
                    continue;

                ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];
                processingUnitData.ReservedOrder = firstProductionOrderData;
                processingUnitData.ProcessedQuantity = 0;
                processingUnitData.CompletionLogOrderId = null;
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
                return false;

            if (string.IsNullOrEmpty(material.ProductionOrderId))
                return false;

            foreach (Unit_ConveyerBelt conveyer in connection.Conveyers)
            {
                if (conveyer.GetCapacityStatus() != CapacityState.Full &&
                    conveyer.InsertMaterial(material))
                    return true;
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

        public void OnUnitMaterialProcessed(ProcessingUnit processingUnit, int bottleQuantity)
        {
            if (bottleQuantity <= 0 ||
                !_unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData) ||
                processingUnitData.ProcessingOrder == null)
                return;

            processingUnitData.ProcessedQuantity += bottleQuantity;

            if (IsOrderProductionFinished(processingUnit, processingUnitData.ProcessingOrder) &&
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
                processingUnitData.ReservedOrder != null)
                return;

            ProductionOrderData nextProductionOrder = GetNextOrderOf(processingUnitData.ProcessingOrder);
            if (nextProductionOrder == null)
                return;

            ProcessingUnit processingUnit = processingUnitData.Unit;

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
            processingUnitData.CompletionLogOrderId = null;
            Debug.Log($"[LineController] Stop_PackML requested: Unit={processingUnit.name}, completedOrder={processingUnitData.ProcessingOrder.OrderId}, nextOrder={targetOrder.OrderId}");
            processingUnit.Stop_PackML();
            processingUnit.SetupMaterial(targetOrder.MaterialSetup);
        }

        public ProductionOrderData GetCurrentOrder(ProcessingUnit processingUnit)
        {
            return _unitTypeToProcessingUnitData.TryGetValue(processingUnit.UnitType, out ProcessingUnitData processingUnitData)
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

            return processingUnitData.ProcessingOrder == productionOrderData &&
                processingUnitData.ProcessedQuantity >= productionOrderData.SourceOrder.TargetQuantity;
        }

        private bool IsPreviousUnitProductionFinished(ProcessingUnit processingUnit)
        {
            ProductionOrderData currentProductionOrder = GetCurrentOrder(processingUnit);
            if (currentProductionOrder == null ||
                !TryGetPrevUnit(processingUnit, currentProductionOrder, out ProcessingUnit previousUnit))
                return true;

            if (GetCurrentOrder(previousUnit) == currentProductionOrder &&
                previousUnit.IsProcessing)
                return false;

            return !HasMaterialInIncomingConveyersForOrder(previousUnit, currentProductionOrder.OrderId);
        }

        private bool HasMaterialInIncomingConveyersForOrder(
            ProcessingUnit processingUnit,
            string productionOrderId)
        {
            ProductionOrderData currentProductionOrder = GetCurrentOrder(processingUnit);

            foreach (LineConnection connection in GetIncomingConnections(processingUnit, currentProductionOrder))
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
            processingUnitData.ReservedOrder = null;
            processingUnitData.ProcessedQuantity = 0;

            Debug.Log($"[LineController] {processingUnit.name} ended changeOver for Order ID : {targetOrder.OrderId}");

            if (HasOrderMaterialBeforeConverter(processingUnit, previousOrder))
            {
                processingUnitData.PendingRouteOrder = targetOrder;
                processingUnitData.PendingDrainOrder = previousOrder;
                return;
            }

            StartProcessingUnitForOrder(processingUnit, targetOrder);
        }

        private void TryStartPendingRouteOrder(ProcessingUnitData processingUnitData)
        {
            if (processingUnitData.PendingRouteOrder == null ||
                HasOrderMaterialBeforeConverter(processingUnitData.Unit, processingUnitData.PendingDrainOrder))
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
                !IsOrderProductionFinished(processingUnit, processingUnitData.ProcessingOrder) ||
                (processingUnit.State != PackMLState.Execute &&
                 processingUnit.State != PackMLState.Stopped) ||
                processingUnit.IsProcessing ||
                !IsStarved(processingUnit))
                return false;

            return IsPreviousUnitProductionFinished(processingUnit);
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

        private void StopAfterLastOrder(ProcessingUnit processingUnit)
        {
            ProcessingUnitData processingUnitData = _unitTypeToProcessingUnitData[processingUnit.UnitType];
            StopOutgoingConveyersForOrder(processingUnit, processingUnitData.ProcessingOrder);
            Debug.Log($"[LineController] Stop_PackML requested after final Order: Unit={processingUnit.name}, order={processingUnitData.ProcessingOrder.OrderId}");
            processingUnit.Stop_PackML();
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
