using System.Collections;
using HollowMall.Core;
using HollowMall.Interaction;
using HollowMall.Modes;
using UnityEngine;

namespace HollowMall.Objectives
{
    /// <summary>
    /// A collectible fuse. Grabbing or touching it adds one fuse to the active
    /// <see cref="NormalMode"/>, plays the pickup sound and hides the prop.
    /// The fuse collider should be a trigger for contact pickups.
    /// </summary>
    public class FusePickup : MonoBehaviour
    {
        [SerializeField] RoundManager round;

        [Header("Feedback")]
        [SerializeField] AudioSource pickupAudio;

        [Tooltip("Optional renderer pulsed while the fuse waits to be collected.")]
        [SerializeField] Renderer blinkRenderer;
        [SerializeField] float blinkInterval = 0.5f;

        bool _collected;
        Coroutine _blink;

        void OnEnable()
        {
            _collected = false;
            if (blinkRenderer != null)
                _blink = StartCoroutine(BlinkRoutine());
        }

        void OnDisable()
        {
            if (_blink != null) StopCoroutine(_blink);
            _blink = null;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_collected || other == null) return;
            if (other.GetComponentInParent<HandGrabber>() != null) Collect();
        }

        void Update()
        {
            if (_collected) return;

            // Grabbing parents the prop under the hand, so the hand in the parent
            // chain is the grab callback we get without touching Grabbable.
            var hand = GetComponentInParent<HandGrabber>();
            if (hand == null) return;

            Collect();

            // The prop is hidden once collected - let the hand drop it.
            if (_collected) hand.Release();
        }

        /// <summary>Adds this fuse to the active Normal Mode. Safe to call more than once.</summary>
        public void Collect()
        {
            if (_collected || round == null) return;

            var normal = round.ActiveMode as NormalMode;
            if (normal == null) return;

            _collected = true;
            normal.CollectFuse();

            if (_blink != null)
            {
                StopCoroutine(_blink);
                _blink = null;
            }

            foreach (var trigger in GetComponentsInChildren<Collider>(true))
                trigger.enabled = false;
            foreach (var visual in GetComponentsInChildren<Renderer>(true))
                visual.enabled = false;

            StartCoroutine(PlayPickupAndHide());
        }

        IEnumerator PlayPickupAndHide()
        {
            if (pickupAudio != null && pickupAudio.clip != null)
            {
                pickupAudio.Play();
                yield return new WaitForSeconds(pickupAudio.clip.length);
            }

            gameObject.SetActive(false);
        }

        IEnumerator BlinkRoutine()
        {
            float interval = Mathf.Max(0.05f, blinkInterval);
            while (true)
            {
                blinkRenderer.enabled = !blinkRenderer.enabled;
                yield return new WaitForSeconds(interval);
            }
        }
    }
}
