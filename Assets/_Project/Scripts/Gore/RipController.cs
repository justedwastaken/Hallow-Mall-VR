using HollowMall.Interaction;
using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>
    /// Monster-side pulling. When both hands hold the same victim,
    /// the separation speed between the hands damages the grabbed joints.
    /// </summary>
    public class RipController : MonoBehaviour
    {
        [SerializeField] HandGrabber leftHand;
        [SerializeField] HandGrabber rightHand;
        [SerializeField] float ripSpeed = 2.5f;
        [SerializeField] float damageRate = 1.2f;

        void Update()
        {
            if (leftHand == null || rightHand == null) return;
            if (!leftHand.HasTarget || !rightHand.HasTarget) return;

            Grabbable left = leftHand.Target;
            Grabbable right = rightHand.Target;

            // Both hands must hold the same victim.
            if (left.OwnerRoot != right.OwnerRoot) return;

            Vector3 separation = rightHand.HandVelocity - leftHand.HandVelocity;
            float speed = separation.magnitude;
            if (speed < ripSpeed) return;

            float dt = Time.deltaTime * damageRate;
            Vector3 direction = separation / speed;

            if (left.Joint != null) left.Joint.ApplySeparation(speed, direction, dt);
            if (right.Joint != null && right.Joint != left.Joint) right.Joint.ApplySeparation(speed, -direction, dt);
        }
    }
}
