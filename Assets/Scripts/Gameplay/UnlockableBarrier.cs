using NutriMind.Core;
using NutriMind.Data;
using NutriMind.Interface;
using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Optional physical gate/barrier in a world scene that blocks an area until
    /// the required checkpoint and/or number of clues have been completed/collected.
    /// </summary>
    public class UnlockableBarrier : MonoBehaviour, IInteractable
    {
        [Header("Area Info")]
        [SerializeField] string areaName = "Next Area";

        [Header("Unlock Requirements")]
        [Tooltip("Checkpoint index (1-3) that must be completed to unlock this path. 0 = none.")]
        [SerializeField] int unlockAfterCheckpoint = 1;
        [Tooltip("Minimum number of world clues/objects collected in this mission. 0 = none.")]
        [SerializeField] int requiredCluesCollected = 0;

        [Header("Optional References")]
        [SerializeField] Collider blockingCollider;
        [SerializeField] GameObject lockedVisual;

        [Header("Gate Rotation Animation (Optional)")]
        [Tooltip("Rotate a door/gate smoothly open instead of hiding the object.")]
        [SerializeField] bool animateGateOpen = false;
        [Tooltip("When Animate Gate Open is enabled, wait until the player enters a trigger collider before swinging open.")]
        [SerializeField] bool openOnTriggerEnter = true;
        [Tooltip("Transform to rotate when opening. Defaults to this object's transform.")]
        [SerializeField] Transform gatePivot;
        [Tooltip("Local Euler angle offset added when the gate swings open (e.g. 0, 90, 0).")]
        [SerializeField] Vector3 openRotationEuler = new Vector3(0f, 90f, 0f);
        [Tooltip("How many seconds the gate takes to rotate open.")]
        [SerializeField] float openDuration = 1.6f;

        public bool IsUnlocked { get; private set; }
        bool gateOpened;
        Quaternion closedLocalRotation;

        public string PromptText => (animateGateOpen && !openOnTriggerEnter && IsUnlocked) ? "Open" : "Unlock Path";
        public bool CanInteract => !IsUnlocked || (animateGateOpen && !openOnTriggerEnter && !gateOpened);

        void Awake()
        {
            int interactLayer = LayerMask.NameToLayer("Interactable");
            if (interactLayer >= 0) gameObject.layer = interactLayer;

            Transform target = gatePivot != null ? gatePivot : transform;
            closedLocalRotation = target.localRotation;

            if (blockingCollider == null)
            {
                var cols = GetComponents<Collider>();
                for (int i = 0; i < cols.Length; i++)
                {
                    if (!cols[i].isTrigger)
                    {
                        blockingCollider = cols[i];
                        break;
                    }
                }
            }
        }

        public void Refresh(MissionData mission, int collectedCluesCount, bool announceIfNewlyUnlocked = true)
        {
            bool cpMet = unlockAfterCheckpoint <= 0
                || (GameSession.Instance != null && mission != null && GameSession.Instance.IsCheckpointCompleted(mission, unlockAfterCheckpoint));
            bool cluesMet = collectedCluesCount >= requiredCluesCollected;

            bool shouldUnlock = cpMet && cluesMet;
            if (shouldUnlock && !IsUnlocked)
            {
                IsUnlocked = true;

                if (!animateGateOpen)
                {
                    if (blockingCollider != null) blockingCollider.enabled = false;
                    if (lockedVisual != null) lockedVisual.SetActive(false);
                    else gameObject.SetActive(false);
                }

                if (announceIfNewlyUnlocked && WorldController.Instance != null)
                {
                    WorldController.Instance.NotifyAreaUnlocked(areaName);
                }
            }
            else if (!shouldUnlock)
            {
                IsUnlocked = false;
                gateOpened = false;
                if (blockingCollider != null) blockingCollider.enabled = true;
                if (lockedVisual != null) lockedVisual.SetActive(true);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            TryOpenFromTrigger(other);
        }

        void OnTriggerStay(Collider other)
        {
            TryOpenFromTrigger(other);
        }

        void TryOpenFromTrigger(Collider other)
        {
            if (!animateGateOpen || !openOnTriggerEnter || !IsUnlocked || gateOpened) return;
            if (other.GetComponentInParent<PlayerController>() == null) return;

            OpenGate();
        }

        void OpenGate()
        {
            if (gateOpened) return;
            gateOpened = true;

            if (blockingCollider != null) blockingCollider.enabled = false;
            if (lockedVisual != null) lockedVisual.SetActive(false);

            Transform target = gatePivot != null ? gatePivot : transform;
            LeanTween.cancel(target.gameObject);
            Vector3 targetEuler = (closedLocalRotation * Quaternion.Euler(openRotationEuler)).eulerAngles;
            LeanTween.rotateLocal(target.gameObject, targetEuler, openDuration)
                .setEase(LeanTweenType.easeInOutSine);
        }

        public void Interact()
        {
            if (IsUnlocked)
            {
                if (animateGateOpen && !openOnTriggerEnter && !gateOpened)
                {
                    AudioManager.PlayClick();
                    OpenGate();
                }
                return;
            }

            string requirement = "";
            if (unlockAfterCheckpoint > 0)
                requirement += "Complete Checkpoint " + unlockAfterCheckpoint;
            if (requiredCluesCollected > 0)
            {
                if (requirement.Length > 0) requirement += " and ";
                requirement += "collect " + requiredCluesCollected + " clue(s)";
            }
            if (string.IsNullOrEmpty(requirement)) requirement = "Explore the current area first";

            SweetAlertPopup.ShowInfo(areaName + " is Locked", requirement + " to unlock this path.");
        }
    }
}
