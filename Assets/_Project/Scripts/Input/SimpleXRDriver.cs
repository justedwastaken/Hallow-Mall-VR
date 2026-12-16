using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace HollowMall.Input
{
    /// <summary>
    /// Minimal XR rig driver for the gray-box: polls OpenXR devices directly
    /// and moves head/hand transforms. No Input Action assets needed.
    /// XRI action-based controllers replace this once the real rig is built.
    /// </summary>
    public class SimpleXRDriver : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] Transform leftHand;
        [SerializeField] Transform rightHand;
        [SerializeField] Vector3 headOffset = Vector3.zero;

        [Tooltip("Eye height added when the runtime cannot provide a Floor tracking origin (e.g. Device origin).")]
        [SerializeField] float fallbackEyeHeight = 1.6f;

        InputDevice _headDevice;
        InputDevice _leftDevice;
        InputDevice _rightDevice;

        public bool LeftGripPressed { get; private set; }
        public bool RightGripPressed { get; private set; }
        public bool LeftTriggerPressed { get; private set; }
        public bool RightTriggerPressed { get; private set; }
        public Vector2 RightThumbstick { get; private set; }

        public Transform LeftHand => leftHand;
        public Transform RightHand => rightHand;

        void Start() => ApplyTrackingOrigin();

        /// <summary>
        /// The head pose is written in world space from the tracked eye pose, so the
        /// tracking origin must be floor-relative or the player spawns at floor level.
        /// Quest supports Floor; if the runtime refuses, fall back to an eye-height offset.
        /// </summary>
        void ApplyTrackingOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);

            bool floor = false;
            foreach (var subsystem in subsystems)
            {
                if (subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor) ||
                    subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor)
                {
                    floor = true;
                    subsystem.TryRecenter();
                }
            }

            if (!floor)
            {
                if (headOffset.y == 0f) headOffset.y = fallbackEyeHeight;
                Debug.LogWarning($"[SimpleXRDriver] Floor tracking origin unavailable - using {fallbackEyeHeight} m eye-height offset.");
            }
            else
            {
                Debug.Log("[SimpleXRDriver] Tracking origin: Floor.");
            }
        }

        void Update()
        {
            if (!_headDevice.isValid) _headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!_leftDevice.isValid) _leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!_rightDevice.isValid) _rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            if (head != null && _headDevice.isValid)
            {
                if (_headDevice.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 headPos))
                    head.position = headPos + headOffset;
                if (_headDevice.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion headRot))
                    head.rotation = headRot;
            }

            DriveHand(_leftDevice, leftHand, out bool leftGrip, out bool leftTrigger);
            DriveHand(_rightDevice, rightHand, out bool rightGrip, out bool rightTrigger);
            LeftGripPressed = leftGrip;
            RightGripPressed = rightGrip;
            LeftTriggerPressed = leftTrigger;
            RightTriggerPressed = rightTrigger;

            RightThumbstick = Vector2.zero;
            if (_rightDevice.isValid && _rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick))
                RightThumbstick = stick;
        }

        static void DriveHand(InputDevice device, Transform hand, out bool grip, out bool trigger)
        {
            grip = trigger = false;
            if (hand == null || !device.isValid) return;

            if (device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos)) hand.localPosition = pos;
            if (device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot)) hand.localRotation = rot;
            device.TryGetFeatureValue(CommonUsages.gripButton, out grip);
            device.TryGetFeatureValue(CommonUsages.triggerButton, out trigger);
        }
    }
}
