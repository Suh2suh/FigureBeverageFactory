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
        public UnitIssueType Issue => _issue;

        private void Awake()
        {
            SetPackMLState(PackMLState.Stopped);
        }

        private void SetPackMLState(PackMLState state)
        {
            PackMLState previous = _state;
            _state = state;
            if (previous != state && FbfQaLog.IsEnabled)
                FbfQaLog.Write("packml", FbfQaLog.Identify(this), null, $"{previous} -> {state}");
        }

        public void SetMode(PackMLMode to)
        {
            if (FbfQaLog.IsEnabled && _mode != to)
                FbfQaLog.Write("mode", FbfQaLog.Identify(this), null, $"{_mode} -> {to}");
            _mode = to;
            Stop_PackML();
        }

        public void AddIssue(UnitIssueType issueType) => SetIssue(_issue | issueType);

        public void RemoveIssue(UnitIssueType issueType) => SetIssue(_issue & ~issueType);

        public void ClearIssue() => SetIssue(UnitIssueType.None);

        private void SetIssue(UnitIssueType issue)
        {
            UnitIssueType previous = _issue;
            _issue = issue;
            if (previous != issue && FbfQaLog.IsEnabled)
                FbfQaLog.Write("issue", FbfQaLog.Identify(this), null, $"{previous} -> {issue}");
        }

        public bool Reset_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Stopped)
                return false;

            SetPackMLState(PackMLState.Resetting);
            RunTransitionAsync(OnResetting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnResetting_PackML();

        public bool Start_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Idle)
                return false;

            SetPackMLState(PackMLState.Starting);
            RunTransitionAsync(OnStarting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnStarting_PackML();

        public bool Stop_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Execute)
                return false;

            SetPackMLState(PackMLState.Stopping);
            RunTransitionAsync(OnStopping_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnStopping_PackML();

        public bool Abort_PackML(UnitIssueType issueType)
        {
            if (_isTransitioning)
                return false;

            AddIssue(issueType);
            SetPackMLState(PackMLState.Aborting);
            RunTransitionAsync(OnAborting_PackML).Forget();
            return true;
        }

        protected abstract UniTask OnAborting_PackML();

        public bool Clear_PackML()
        {
            if (_isTransitioning || _state != PackMLState.Aborted)
                return false;

            SetPackMLState(PackMLState.Clearing);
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
                    SetPackMLState(PackMLState.Idle);
                    break;
                case PackMLState.Stopping:
                    SetPackMLState(PackMLState.Stopped);
                    break;
                case PackMLState.Starting:
                    SetPackMLState(PackMLState.Execute);
                    break;
                case PackMLState.Aborting:
                    SetPackMLState(PackMLState.Aborted);
                    break;
                case PackMLState.Clearing:
                    SetPackMLState(PackMLState.Stopped);
                    ClearIssue();
                    break;
            }
        }
    }
}
