using NutriMind.Core;
using NutriMind.Interface;
using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// World-space "NutriMind Challenge" station. Players can walk up and tap Interact
    /// to take randomized minus-points mind challenges at any time.
    /// </summary>
    public class MindChallengeStation : MonoBehaviour, IInteractable
    {
        [SerializeField] string promptText = "Mind Challenge";
        [SerializeField] float spinSpeed = 40f;

        Vector3 basePos;

        public string PromptText => promptText;
        public bool CanInteract => true;

        void Awake()
        {
            int interactLayer = LayerMask.NameToLayer("Interactable");
            if (interactLayer >= 0) gameObject.layer = interactLayer;
            basePos = transform.position;
        }

        void Update()
        {
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.1f);
        }

        public void Interact()
        {
            AudioManager.PlayClick();
            var player = FindAnyObjectByType<PlayerController>();
            if (player != null) player.InputEnabled = false;

            MindChallengePanel.StartChallenge(() =>
            {
                if (player != null) player.InputEnabled = true;
                var hud = FindAnyObjectByType<HUDController>();
                if (hud != null && GameSession.Instance != null && GameSession.Instance.CurrentMission != null)
                {
                    hud.Refresh(GameSession.Instance.CurrentMission);
                }
            });
        }
    }
}
