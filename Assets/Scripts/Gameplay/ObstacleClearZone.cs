using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Place a BoxCollider (Is Trigger = true) right after an obstacle course.
    /// When the player finishes the obstacle and enters this trigger, WorldController
    /// reveals the discoverable object(s) for that stage.
    /// </summary>
    public class ObstacleClearZone : MonoBehaviour
    {
        [Tooltip("1 = First obstacle, 2 = Second obstacle, 3 = Third obstacle.")]
        [SerializeField] int obstacleStage = 1;
        [SerializeField] string clearedToast = "Obstacle cleared! Hidden clue(s) revealed!";

        bool triggered;

        void OnTriggerEnter(Collider other)
        {
            if (triggered) return;
            if (other.GetComponentInParent<PlayerController>() == null) return;

            triggered = true;
            if (WorldController.Instance != null)
            {
                WorldController.Instance.OnObstacleCleared(obstacleStage, clearedToast);
            }
        }
    }
}
