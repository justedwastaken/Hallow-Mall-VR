using System;
using System.Collections.Generic;
using HollowMall.Gore;
using UnityEngine;
using UnityEngine.Events;

namespace HollowMall.Player
{
    public enum InjuryState
    {
        Healthy,
        Wounded,
        Crippled,
        Dead
    }

    /// <summary>
    /// Tracks lost limbs and drives feedback states:
    /// head gone = dead, one arm = wounded (blurry edges + heartbeat),
    /// leg or both arms = crippled.
    /// </summary>
    public class InjuryController : MonoBehaviour
    {
        [SerializeField] HeartbeatController heartbeat;

        [Tooltip("Raised with a 0-1 blur weight. Hook a URP Volume adapter to it (Vignette / Color Adjustments).")]
        [SerializeField] UnityEvent<float> blurChanged;

        [Range(0f, 1f)][SerializeField] float woundedBlur = 0.35f;
        [Range(0f, 1f)][SerializeField] float crippledBlur = 0.6f;

        readonly HashSet<LimbId> _lost = new();

        public InjuryState State { get; private set; } = InjuryState.Healthy;
        public event Action<InjuryState> StateChanged;
        public event Action<LimbId> LimbLost;

        public void ApplyLimbLoss(LimbId limb)
        {
            if (!_lost.Add(limb)) return;
            LimbLost?.Invoke(limb);
            Recalculate();
        }

        void Recalculate()
        {
            bool headLost = _lost.Contains(LimbId.Head);
            bool legLost = _lost.Contains(LimbId.LeftLeg) || _lost.Contains(LimbId.RightLeg);
            int armsLost = (_lost.Contains(LimbId.LeftArm) ? 1 : 0) + (_lost.Contains(LimbId.RightArm) ? 1 : 0);

            if (headLost) SetState(InjuryState.Dead);
            else if (legLost || armsLost >= 2) SetState(InjuryState.Crippled);
            else if (armsLost == 1 || _lost.Contains(LimbId.Jaw)) SetState(InjuryState.Wounded);
        }

        void SetState(InjuryState state)
        {
            if (state == State) return;
            State = state;
            ApplyFeedback(state);
            StateChanged?.Invoke(state);
        }

        void ApplyFeedback(InjuryState state)
        {
            float severity = state switch
            {
                InjuryState.Healthy => 0f,
                InjuryState.Wounded => 0.45f,
                InjuryState.Crippled => 0.8f,
                _ => 1f
            };

            if (heartbeat != null) heartbeat.SetSeverity(severity);

            float blur = state switch
            {
                InjuryState.Healthy => 0f,
                InjuryState.Wounded => woundedBlur,
                InjuryState.Crippled => crippledBlur,
                _ => 1f
            };
            blurChanged?.Invoke(blur);
        }
    }
}
