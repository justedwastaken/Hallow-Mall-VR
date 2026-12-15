using HollowMall.Core;
using HollowMall.Interaction;
using UnityEngine;

namespace HollowMall.UI
{
    public enum DebugButtonAction
    {
        StartRound,
        ClearBloodAndBodies,
        ForceMonster,
        ForceMonkey,
        SpawnGoreRagdoll,
        ToggleMode
    }

    /// <summary>
    /// Physical start-room button: touching it with a hand fires a debug action.
    /// Needs a trigger collider on this object and a collider on the hands.
    /// </summary>
    public class DebugButton : MonoBehaviour
    {
        [SerializeField] DebugButtonAction action;
        [SerializeField] RoundManager round;
        [SerializeField] DebugPanelController panel;
        [SerializeField] Transform buttonVisual;
        [SerializeField] float pressDepth = 0.02f;

        Vector3 _restLocal;
        bool _pressed;

        void Start()
        {
            if (buttonVisual != null) _restLocal = buttonVisual.localPosition;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_pressed || other == null) return;
            if (other.GetComponentInParent<HandGrabber>() == null) return;

            Fire();
            Press();
        }

        void Fire()
        {
            switch (action)
            {
                case DebugButtonAction.StartRound:
                    if (round != null) round.StartRound();
                    break;
                case DebugButtonAction.ClearBloodAndBodies:
                    if (panel != null) panel.ClearBloodAndBodies();
                    break;
                case DebugButtonAction.ForceMonster:
                    if (panel != null) panel.ForceMonster();
                    break;
                case DebugButtonAction.ForceMonkey:
                    if (panel != null) panel.ForceMonkey();
                    break;
                case DebugButtonAction.SpawnGoreRagdoll:
                    if (panel != null) panel.SpawnGoreRagdoll();
                    break;
                case DebugButtonAction.ToggleMode:
                    if (panel != null) panel.ToggleMode();
                    break;
            }
        }

        void Press()
        {
            _pressed = true;
            if (buttonVisual != null) buttonVisual.localPosition = _restLocal + Vector3.down * pressDepth;
            Invoke(nameof(ResetButton), 0.25f);
        }

        void ResetButton()
        {
            if (buttonVisual != null) buttonVisual.localPosition = _restLocal;
            _pressed = false;
        }
    }
}
