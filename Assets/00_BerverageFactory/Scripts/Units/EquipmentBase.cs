using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace FBFactory
{
    public abstract class EquipmentBase : MonoBehaviour
    {
        [SerializeField, ReadOnly] protected PackMLMode _mode = PackMLMode.Production;
        [SerializeField, ReadOnly] protected PackMLState _state = PackMLState.Stopped;
        [SerializeField, ReadOnly] protected UnitIssueType _issue = UnitIssueType.None;

        private bool _isTransitioning;

        public PackMLState State => _state;

        private void Awake()
        {
            _state = PackMLState.Stopped;
        }

        public void SetMode(PackMLMode to)
        {
            _mode = to;
            Stop_PackML();
        }

        public void AddIssue(UnitIssueType issueType) => _issue |= issueType;

        public void RemoveIssue(UnitIssueType issueType) => _issue &= ~issueType;

        public void ClearIssue() => _issue = UnitIssueType.None;

        public bool Reset_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Stopped)
                return false;

            _state = PackMLState.Resetting;
            RunTransitionAsync(OnResetting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnResetting_PackML();

        public bool Start_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Idle)
                return false;

            _state = PackMLState.Starting;
            RunTransitionAsync(OnStarting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnStarting_PackML();

        public bool Stop_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Execute)
                return false;

            _state = PackMLState.Stopping;
            RunTransitionAsync(OnStopping_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnStopping_PackML();

        public bool Abort_PackML(UnitIssueType issueType)
        {
            if (_isTransitioning)
                return false;

            AddIssue(issueType);
            _state = PackMLState.Aborting;
            RunTransitionAsync(OnAborting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnAborting_PackML();

        public bool Clear_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Aborted)
                return false;

            _state = PackMLState.Clearing;
            RunTransitionAsync(OnClearing_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnClearing_PackML();

        private async UniTask RunTransitionAsync(Func<UniTask> transition)
        {
            _isTransitioning = true;
            await transition();
            _isTransitioning = false;
            StateComplete();
        }

        protected void StateComplete()
        {
            switch (_state)
            {
                case PackMLState.Resetting:
                    _state = PackMLState.Idle;
                    break;
                case PackMLState.Stopping:
                    _state = PackMLState.Stopped;
                    break;
                case PackMLState.Starting:
                    _state = PackMLState.Execute;
                    break;
                case PackMLState.Aborting:
                    _state = PackMLState.Aborted;
                    break;
                case PackMLState.Clearing:
                    _state = PackMLState.Stopped;
                    ClearIssue();
                    break;
            }
        }
    }
}
