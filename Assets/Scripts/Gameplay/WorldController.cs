using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using NutriMind.Core;
using NutriMind.Data;
using NutriMind.Interface;

namespace NutriMind.Gameplay
{
    // One per world scene (World_LiteraQuest, World_Science, World_Wellness).
    // Loads the selected mission, feeds the 3 stations, runs checkpoints and the final challenge.
    public class WorldController : MonoBehaviour
    {
        public static WorldController Instance { get; private set; }

        [Tooltip("ENG, SCI or PEH. Must match the content file names (ENG_G5.json ...).")]
        [SerializeField] string worldId = "ENG";

        [Header("Scene references")]
        [SerializeField] PlayerController player;
        [SerializeField] InteractionDetector detector;
        [SerializeField] CheckpointStation[] stations;
        [SerializeField] CheckpointFlow flow;

        [Header("UI references")]
        [SerializeField] HUDController hud;
        [SerializeField] MissionIntroPanel introPanel;
        [SerializeField] ActivityPanel finalChallengePanel;
        [SerializeField] RewardPanel rewardPanel;

        MissionData mission;
        bool busy;
        readonly List<WorldDiscoverable> discoverables = new List<WorldDiscoverable>();
        readonly List<UnlockableBarrier> barriers = new List<UnlockableBarrier>();

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator Start()
        {
            GameSession session = GameSession.Instance;
            session.SelectedWorldId = worldId;

            mission = session.CurrentMission;
            if (mission == null)
            {
                hud.Toast("Mission content not found. Check Resources/Content.");
                yield break;
            }

            for (int i = 0; i < stations.Length; i++)
            {
                CheckpointData data = mission.checkpoints.Find(c => c.index == stations[i].checkpointIndex);
                if (data != null) stations[i].Setup(mission, data);
            }

            SetupDiscoverablesAndBarriers();

            hud.SetMission(mission);
            hud.Refresh(mission);

            busy = true;
            player.InputEnabled = false;
            introPanel.Show(mission);
            yield return new WaitUntil(() => introPanel.IsDone);

            // Student quit after checkpoint 3 last time? Go straight to the final challenge.
            yield return TryRunFinalChallenge();

            busy = false;
            player.InputEnabled = true;
        }

        void Update()
        {
            if (hud == null || detector == null) return;

            bool canPrompt = !busy && detector.Current != null;
            hud.SetInteractPrompt(canPrompt ? detector.Current.PromptText : null);
        }

        // Hook the HUD Interact button's OnClick to this.
        public void OnInteractButton()
        {
            if (!busy) detector.Interact();
        }

        public void StartCheckpoint(CheckpointStation station)
        {
            if (busy || station.Data == null) return;

            if (!GameSession.Instance.IsCheckpointUnlocked(mission, station.checkpointIndex))
            {
                hud.Toast("Finish Checkpoint " + (station.checkpointIndex - 1) + " first.");
                return;
            }
            StartCoroutine(RunCheckpoint(station));
        }

        IEnumerator RunCheckpoint(CheckpointStation station)
        {
            busy = true;
            player.InputEnabled = false;

            yield return flow.Run(mission, station.Data);

            for (int i = 0; i < stations.Length; i++) stations[i].Refresh();
            RefreshBarriers(true);
            hud.Refresh(mission);

            int nextCp = station.checkpointIndex + 1;
            CheckpointData nextData = mission.checkpoints.Find(c => c.index == nextCp);
            if (nextData != null && hud != null)
            {
                hud.Toast("Unlocked: " + nextData.title);
            }

            yield return TryRunFinalChallenge();

            busy = false;
            player.InputEnabled = true;
        }

        IEnumerator TryRunFinalChallenge()
        {
            GameSession session = GameSession.Instance;
            bool allDone = session.CompletedCheckpointCount(mission) >= mission.checkpoints.Count;
            if (!allDone || session.IsFinalChallengeComplete(mission)) yield break;

            FinalChallengeData challenge = mission.finalChallenge;

            // Placeholder panel until you build the real final challenges (Step 9 in the guide).
            finalChallengePanel.ShowFinal(challenge);
            yield return new WaitUntil(() => finalChallengePanel.IsDone);

            int points = session.CompleteFinalChallenge(mission);
            rewardPanel.Show("Mission Complete!", challenge.rewardName, points, "Back to Missions");
            yield return new WaitUntil(() => rewardPanel.IsDone);

            hud.Refresh(mission);
            ExitToMissionSelect();
        }

        // Hook your pause menu's "Back" button to this as well.
        public void ExitToMissionSelect()
        {
            if (Application.CanStreamedLevelBeLoaded(SceneNames.MissionSelect))
            {
                NutriMind.Interface.MenuNavigation.Cooldown(0.6f);
                SceneManager.LoadScene(SceneNames.MissionSelect);
            }
            else if (hud != null)
            {
                hud.Toast("The MissionSelect scene is not in Build Settings yet.");
            }
        }

        void SetupDiscoverablesAndBarriers()
        {
            discoverables.Clear();
            discoverables.AddRange(FindObjectsByType<WorldDiscoverable>(FindObjectsInactive.Include, FindObjectsSortMode.None));

            barriers.Clear();
            barriers.AddRange(FindObjectsByType<UnlockableBarrier>(FindObjectsInactive.Include, FindObjectsSortMode.None));

            // Zero-setup default discoverables for LiteraQuest if none are manually placed in the scene
            if (discoverables.Count == 0 && worldId == WorldCatalog.Eng && stations != null && stations.Length > 0)
            {
                SpawnDefaultLiteraQuestDiscoverables();
            }

            for (int i = 0; i < discoverables.Count; i++)
            {
                discoverables[i].RefreshState();
            }

            RefreshBarriers(false);
        }

        void SpawnDefaultLiteraQuestDiscoverables()
        {
            string mId = mission != null ? mission.id : "ENG";
            string mTitle = mission != null ? mission.title : "LiteraQuest";

            var defs = new (int cpIndex, string suffix, string title, string msg, DiscoverableKind kind, Color color, Vector3 offset)[]
            {
                (1, "book", "Storybook Clue",
                    "You inspect an open village storybook for \"" + mTitle + "\". Look closely at the characters, setting, and problem!",
                    DiscoverableKind.Book, new Color(0.25f, 0.65f, 1f), new Vector3(2.8f, 0f, 1.8f)),
                (2, "clue", "Hidden Clue",
                    "You found a hidden clue on the path! Keep paying attention to details as you head toward the next station.",
                    DiscoverableKind.Clue, new Color(1f, 0.82f, 0.2f), new Vector3(-2.8f, 0f, 1.6f)),
                (3, "key", "Library Key",
                    "You collected a shining Library Key! Finish the final checkpoint to unlock the mission finale.",
                    DiscoverableKind.Key, new Color(0.35f, 0.95f, 0.55f), new Vector3(2.5f, 0f, -2.0f)),
            };

            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                CheckpointStation anchor = null;
                for (int s = 0; s < stations.Length; s++)
                {
                    if (stations[s] != null && stations[s].checkpointIndex == d.cpIndex)
                    {
                        anchor = stations[s];
                        break;
                    }
                }
                if (anchor == null) anchor = stations[0];
                if (anchor == null) continue;

                PrimitiveType shape = d.kind == DiscoverableKind.Book ? PrimitiveType.Cube
                    : d.kind == DiscoverableKind.Key ? PrimitiveType.Cylinder
                    : PrimitiveType.Sphere;

                var go = GameObject.CreatePrimitive(shape);
                go.name = "LiteraQuest_" + d.suffix;
                Vector3 pos = anchor.transform.position + d.offset;
                if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit groundHit, 20f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos.y = groundHit.point.y + 0.35f;
                }
                else
                {
                    pos.y = anchor.transform.position.y + 0.35f;
                }
                go.transform.position = pos;
                go.transform.localScale = d.kind == DiscoverableKind.Book
                    ? new Vector3(0.55f, 0.14f, 0.7f)
                    : d.kind == DiscoverableKind.Key
                        ? new Vector3(0.32f, 0.35f, 0.32f)
                        : new Vector3(0.45f, 0.45f, 0.45f);

                // Replace default solid collider with a generous trigger sphere for InteractionDetector.
                // DestroyImmediate is required here (not Destroy) so the collider is gone in the same
                // frame before we add the trigger sphere — otherwise both briefly coexist.
                var defaultCol = go.GetComponent<Collider>();
                if (defaultCol != null) DestroyImmediate(defaultCol);
                var trigger = go.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 1.5f; // kept within InteractionDetector radius (3 m)

                var rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    var mat = new Material(rend.sharedMaterial);
                    mat.color = d.color;
                    rend.material = mat;
                }

                var item = go.AddComponent<WorldDiscoverable>();
                int unlockReq = d.cpIndex > 1 ? d.cpIndex : 0;
                item.ConfigureRuntime(mId + "_" + d.suffix, d.title, d.msg, d.kind, unlockReq, 5);
                discoverables.Add(item);
            }
        }

        public void OnDiscoverableCollected(WorldDiscoverable item, int awardedPoints)
        {
            if (hud != null)
            {
                hud.Refresh(mission);
                int collected = CountCollectedDiscoverables();
                string toast = item.Title + " collected! (" + collected + "/" + discoverables.Count + ")";
                if (awardedPoints > 0) toast += " +" + awardedPoints + " pts";
                hud.Toast(toast);
            }

            if (!string.IsNullOrEmpty(item.Title))
            {
                busy = true;
                if (player != null) player.InputEnabled = false;
                string body = !string.IsNullOrEmpty(item.DiscoveryMessage)
                    ? item.DiscoveryMessage
                    : (item.Title + " added to your discoveries!");
                if (awardedPoints > 0) body += "\n\n(+" + awardedPoints + " Points)";
                SweetAlertPopup.ShowInfo(item.Title, body, true, () =>
                {
                    busy = false;
                    if (player != null) player.InputEnabled = true;
                });
            }

            RefreshBarriers(true);
        }

        public void NotifyAreaUnlocked(string areaName)
        {
            if (hud != null)
            {
                hud.Toast("New Area Unlocked: " + areaName + "!");
            }
        }

        int CountCollectedDiscoverables()
        {
            int count = 0;
            for (int i = 0; i < discoverables.Count; i++)
            {
                if (discoverables[i] != null && discoverables[i].IsCollected) count++;
            }
            return count;
        }

        void RefreshBarriers(bool announce)
        {
            int collected = CountCollectedDiscoverables();
            for (int i = 0; i < barriers.Count; i++)
            {
                if (barriers[i] != null) barriers[i].Refresh(mission, collected, announce);
            }
        }
    }
}
