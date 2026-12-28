using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace FBFactory
{
    public class MES : SingletonBase<MES>
    {
        [SerializeField] private LineController _lineController;
        [FormerlySerializedAs("_orders")]
        [SerializeField] private List<MESOrderData> _mesOrderDataList;
        [SerializeField, ReadOnly] private List<OrderProductionStatus> _orderStatus;
        private Dictionary<string, OrderProductionStatus> _orderStatusById = new();
        private bool _isInit = false;


        private void Start()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (_isInit)
                return;

            _orderStatusById.Clear();

            for (int sequence = 0; sequence < _mesOrderDataList.Count; sequence++)
            {
                MESOrderData orderData = _mesOrderDataList[sequence];

                if (string.IsNullOrEmpty(orderData.OrderId))
                    orderData.OrderId = Guid.NewGuid().ToString("N");

                OrderProductionStatus orderStatus = new()
                {
                    Order = orderData,
                    SourceReleased = 0,
                    Yield = 0,
                    Scrap = 0,
                    Retained = 0,
                    HasQuantityMismatch = false,
                };

                _orderStatus.Add(orderStatus);
                _orderStatusById.Add(orderData.OrderId, orderStatus);
            }

            _lineController.ConfigureOrders(_mesOrderDataList);

            _isInit = true;
        }


        public void OnProduced(string orderId)
        {
            if (!_orderStatusById.TryGetValue(orderId, out OrderProductionStatus orderStatus))
            {
                Debug.LogError($"[{nameof(MES)}] Cannot record yield for unknown OrderId={orderId}");
                return;
            }

            orderStatus.Yield++;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("yield", nameof(MES), orderId, $"total={orderStatus.Yield}");
        }

        public void OnRejected(string orderId)
        {
            if (!_orderStatusById.TryGetValue(orderId, out OrderProductionStatus orderStatus))
            {
                Debug.LogError($"[{nameof(MES)}] Cannot record scrap for unknown OrderId={orderId}");
                return;
            }

            orderStatus.Scrap++;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("scrap", nameof(MES), orderId, $"total={orderStatus.Scrap}");
        }

        public void RecordSourceReleased(string orderId, int bottleCount)
        {
            if (bottleCount <= 0 || !TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus))
                return;

            orderStatus.SourceReleased += bottleCount;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("source-released", nameof(MES), orderId, $"total={orderStatus.SourceReleased}");
        }

        public void RecordRetained(string orderId, int bottleCount)
        {
            if (bottleCount <= 0 || !TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus))
                return;

            orderStatus.Retained += bottleCount;
            if (FbfQaLog.IsEnabled)
                FbfQaLog.Write("retained", nameof(MES), orderId, $"total={orderStatus.Retained}");
        }

        public int GetSourceReleasedCount(string orderId)
        {
            return TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus)
                ? orderStatus.SourceReleased
                : 0;
        }

        internal void WriteQaSnapshot()
        {
            foreach (var orderStatus in _orderStatusById.Values)
                FbfQaLog.Write("snapshot-mes", nameof(MES), orderStatus.Order.OrderId,
                    $"source={orderStatus.SourceReleased} yield={orderStatus.Yield} scrap={orderStatus.Scrap} retained={orderStatus.Retained} mismatch={orderStatus.HasQuantityMismatch}");
        }

        public int GetFinishedGoodsCount(string orderId)
        {
            return TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus)
                ? orderStatus.Yield
                : 0;
        }

        public int GetScrapCount(string orderId)
        {
            return TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus)
                ? orderStatus.Scrap
                : 0;
        }

        public int GetRetainedCount(string orderId)
        {
            return TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus)
                ? orderStatus.Retained
                : 0;
        }

        public bool EvaluateQuantityMismatchAfterDrain(string orderId)
        {
            if (!TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus))
                return false;

            bool hasQuantityMismatch =
                orderStatus.Yield + orderStatus.Scrap + orderStatus.Retained != orderStatus.SourceReleased;

            if (hasQuantityMismatch && !orderStatus.HasQuantityMismatch)
            {
                Debug.LogError(
                    $"[{nameof(MES)}] Quantity mismatch for OrderId={orderId}: " +
                    $"sourceReleased={orderStatus.SourceReleased}, finishedGoods={orderStatus.Yield}, " +
                    $"scrap={orderStatus.Scrap}, retained={orderStatus.Retained}");
            }

            if (FbfQaLog.IsEnabled && hasQuantityMismatch && !orderStatus.HasQuantityMismatch)
                FbfQaLog.Write("quantity-mismatch", nameof(MES), orderId,
                    $"source={orderStatus.SourceReleased} yield={orderStatus.Yield} scrap={orderStatus.Scrap} retained={orderStatus.Retained}");
            orderStatus.HasQuantityMismatch = hasQuantityMismatch;
            return orderStatus.HasQuantityMismatch;
        }

        public bool HasQuantityMismatch(string orderId)
        {
            return TryGetOrderProductionStatus(orderId, out OrderProductionStatus orderStatus) &&
                   orderStatus.HasQuantityMismatch;
        }

        private bool TryGetOrderProductionStatus(string orderId, out OrderProductionStatus orderStatus)
        {
            orderStatus = null;

            if (string.IsNullOrEmpty(orderId) || !_orderStatusById.TryGetValue(orderId, out orderStatus))
            {
                Debug.LogError($"[{nameof(MES)}] Cannot find production status for OrderId={orderId}");
                return false;
            }

            return true;
        }
    }


    [System.Serializable]
    class OrderProductionStatus
    {
        public MESOrderData Order;
        public int SourceReleased;
        public int Yield;
        public int Scrap;
        public int Retained;
        public bool HasQuantityMismatch;
    }

    [System.Serializable]
    public class MESOrderData
    {
        [ReadOnly] public string OrderId;
        [ReadOnly] public int ProductionSequence;
        [field: SerializeField] public BOMScriptableObject BOM { get; private set; }
        [field: SerializeField] public int TargetQuantity { get; private set; }
    }
}
