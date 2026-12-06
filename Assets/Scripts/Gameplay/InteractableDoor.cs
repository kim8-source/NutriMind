using NutriMind.Core;
using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Normal interactive door that shows an "Open" (and optionally "Close") Interact prompt
    /// when the player enters its trigger collider, and smoothly rotates open using LeanTween.
    /// </summary>
    public class InteractableDoor : MonoBehaviour, IInteractable
    {
        [Header("Door Rotation")]
        [Tooltip("Transform to rotate when opening. Defaults to this object's transform.")]
        [SerializeField] Transform doorPivot;
        [Tooltip("Local Euler angle offset when open (e.g. 0, -90, 0).")]
        [SerializeField] Vector3 openRotationEuler = new Vector3(0f, -90f, 0f);
        [Tooltip("How many seconds the door takes to rotate open/closed.")]
        [SerializeField] float openDuration = 1.2f;

        [Header("Prompt & Behavior")]
        [SerializeField] string openPrompt = "Open";
        [SerializeField] string closePrompt = "Close";
        [SerializeField] bool allowClose = true;
        [Tooltip("Optional solid collider to disable while open. Leave empty if the collider is on the rotating door itself.")]
        [SerializeField] Collider blockingCollider;

        bool isOpen;
        Quaternion closedLocalRotation;

        public string PromptText => isOpen ? closePrompt : openPrompt;
        public bool CanInteract => allowClose || !isOpen;

        void Awake()
        {
            // Ensure InteractionDetector (which filters to Layer 7 "Interactable") detects this door's trigger.
            int interactLayer = LayerMask.NameToLayer("Interactable");
            if (interactLayer >= 0) gameObject.layer = interactLayer;

            Transform target = doorPivot != null ? doorPivot : transform;
            // Disable any door-prefab Animator (e.g. glass_panel_1_with_door) so it doesn't overwrite LeanTween rotation.
            Animator prefabAnim = target.GetComponentInParent<Animator>();
            if (prefabAnim != null) prefabAnim.enabled = false;

            closedLocalRotation = target.localRotation;
        }

        public void Interact()
        {
            if (!CanInteract) return;

            AudioManager.PlayClick();
            isOpen = !isOpen;

            if (blockingCollider != null)
            {
                blockingCollider.enabled = !isOpen;
            }

            Transform target = doorPivot != null ? doorPivot : transform;
            LeanTween.cancel(target.gameObject);

            Quaternion targetRot = isOpen
                ? closedLocalRotation * Quaternion.Euler(openRotationEuler)
                : closedLocalRotation;

            LeanTween.rotateLocal(target.gameObject, targetRot.eulerAngles, openDuration)
                .setEase(LeanTweenType.easeInOutSine);
        }
    }
}
