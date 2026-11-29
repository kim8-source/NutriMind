using NutriMind.Core;
using NutriMind.Interface;
using UnityEngine;

namespace NutriMind.Gameplay
{
    public enum DiscoverableKind
    {
        Clue,
        Book,
        Object,
        Key
    }

    /// <summary>
    /// World-space discoverable item (hidden clue, inspectable book, key, or story object)
    /// for the "Explore" and "Discover and collect" steps of the LiteraQuest Game Loop.
    /// </summary>
    public class WorldDiscoverable : MonoBehaviour, IInteractable
    {
        [Header("Identity")]
        [SerializeField] string discoveryId;
        [SerializeField] string title = "Hidden Clue";
        [TextArea(2, 5)]
        [SerializeField] string discoveryMessage = "You found a clue that helps piece the story together!";
        [SerializeField] DiscoverableKind kind = DiscoverableKind.Clue;

        [Header("Progression & Rewards")]
        [Tooltip("Optional: checkpoint index (1-3) that must be unlocked before this item appears. 0 = always available.")]
        [SerializeField] int requireCheckpointUnlocked = 0;
        [SerializeField] int bonusPoints = 5;
        [SerializeField] bool hideAfterCollect = true;

        [Header("Visuals")]
        [SerializeField] bool bobAndSpin = true;
        [SerializeField] Transform visualTarget;

        public bool IsCollected { get; private set; }
        public string DiscoveryId => discoveryId;
        public string Title => title;
        public string DiscoveryMessage => discoveryMessage;
        public DiscoverableKind Kind => kind;

        Vector3 baseLocalPos;

        public string PromptText
        {
            get
            {
                switch (kind)
                {
                    case DiscoverableKind.Book: return "Inspect Book";
                    case DiscoverableKind.Key: return "Take Key";
                    case DiscoverableKind.Object: return "Inspect";
                    default: return "Collect Clue";
                }
            }
        }

        public bool CanInteract
        {
            get
            {
                if (IsCollected) return false;
                if (requireCheckpointUnlocked > 0 && GameSession.Instance != null)
                {
                    var mission = GameSession.Instance.CurrentMission;
                    if (mission != null && !GameSession.Instance.IsCheckpointUnlocked(mission, requireCheckpointUnlocked))
                        return false;
                }
                return true;
            }
        }

        public void ConfigureRuntime(string id, string itemTitle, string message, DiscoverableKind itemKind, int unlockAfterCp = 0, int points = 5)
        {
            discoveryId = id;
            title = itemTitle;
            discoveryMessage = message;
            kind = itemKind;
            requireCheckpointUnlocked = unlockAfterCp;
            bonusPoints = points;
            RefreshState();
        }

        void Awake()
        {
            if (visualTarget == null) visualTarget = transform;
            baseLocalPos = visualTarget.localPosition;

            // InteractionDetector on Prefab_Player filters to the "Interactable" layer (layer 7).
            int interactLayer = LayerMask.NameToLayer("Interactable");
            if (interactLayer >= 0) gameObject.layer = interactLayer;

            // If attached to a scaled-down FBX mesh (e.g. 0.012 scale), ensure the trigger sphere
            // still has a usable world-space radius (~1.5 m).
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null && sphere.isTrigger)
            {
                Vector3 lossy = transform.lossyScale;
                float maxScale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
                if (maxScale > 0.0001f && sphere.radius * maxScale < 1.5f)
                {
                    sphere.radius = 1.5f / maxScale;
                }
            }
        }

        void Start()
        {
            if (string.IsNullOrEmpty(discoveryId))
            {
                string missionId = GameSession.Instance != null && GameSession.Instance.CurrentMission != null
                    ? GameSession.Instance.CurrentMission.id
                    : "WORLD";
                discoveryId = missionId + "_" + gameObject.name;
            }
            RefreshState();
        }

        public void RefreshState()
        {
            if (GameSession.Instance != null && !string.IsNullOrEmpty(discoveryId))
            {
                IsCollected = GameSession.Instance.HasDiscovery(discoveryId);
            }

            if (hideAfterCollect && IsCollected)
            {
                gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (!bobAndSpin || visualTarget == null || IsCollected) return;
            float bob = Mathf.Sin(Time.time * 2.2f) * 0.12f;
            visualTarget.localPosition = baseLocalPos + Vector3.up * bob;
            visualTarget.Rotate(Vector3.up, 45f * Time.deltaTime, Space.World);
        }

        public void Interact()
        {
            if (!CanInteract) return;

            AudioManager.PlayClick();
            IsCollected = true;

            int awarded = 0;
            if (GameSession.Instance != null)
            {
                awarded = GameSession.Instance.AwardDiscoveryPoints(discoveryId, bonusPoints);
            }

            if (WorldController.Instance != null)
            {
                WorldController.Instance.OnDiscoverableCollected(this, awarded);
            }
            else
            {
                string msg = string.IsNullOrEmpty(discoveryMessage) ? "Discovered!" : discoveryMessage;
                if (awarded > 0) msg += "\n\n(+" + awarded + " Points)";
                SweetAlertPopup.ShowInfo(title, msg);
            }

            if (hideAfterCollect)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
