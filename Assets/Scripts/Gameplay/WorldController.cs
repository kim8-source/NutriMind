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

            yield return flow.Run(mission, station.Data, station);

            for (int i = 0; i < stations.Length; i++) stations[i].Refresh();
            RefreshDiscoverables();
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

            // Infer checkpointIndex from the nearest station for any discoverable left at 0.
            if (stations != null && stations.Length > 0)
            {
                for (int i = 0; i < discoverables.Count; i++)
                {
                    WorldDiscoverable d = discoverables[i];
                    if (d == null || d.CheckpointIndex > 0) continue;

                    CheckpointStation nearest = null;
                    float bestDist = float.MaxValue;
                    for (int s = 0; s < stations.Length; s++)
                    {
                        if (stations[s] == null) continue;
                        float dist = (d.transform.position - stations[s].transform.position).sqrMagnitude;
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            nearest = stations[s];
                        }
                    }
                    if (nearest != null)
                    {
                        d.SetCheckpointIndex(nearest.checkpointIndex);
                    }
                }
            }

            // Spawn a random-positioned placeholder object for any checkpoint (1-3) that has no assigned discoverable yet.
            SpawnMissingCheckpointPlaceholders();

            RefreshDiscoverables();
            RefreshBarriers(false);
        }

        int GetCurrentCheckpointIndex()
        {
            if (mission == null || GameSession.Instance == null) return 1;
            for (int cp = 1; cp <= 3; cp++)
            {
                if (!GameSession.Instance.IsCheckpointCompleted(mission, cp))
                    return cp;
            }
            return 0; // All checkpoints completed
        }

        void RefreshDiscoverables()
        {
            int activeCp = GetCurrentCheckpointIndex();
            for (int i = 0; i < discoverables.Count; i++)
            {
                if (discoverables[i] != null)
                {
                    discoverables[i].RefreshState(activeCp);
                }
            }
        }

        void SpawnMissingCheckpointPlaceholders()
        {
            if (stations == null || stations.Length == 0) return;

            string mId = mission != null ? mission.id : worldId;
            string mTitle = mission != null ? mission.title : worldId;

            var placeholderDefs = new (string suffix, string title, string msg, DiscoverableKind kind, Color color, PrimitiveType shape)[]
            {
                ("placeholder_cp1", "Hidden Clue",
                    "You found a hidden clue for \"" + mTitle + "\"! Look closely at the details as you continue.",
                    DiscoverableKind.Book, new Color(0.25f, 0.65f, 1f), PrimitiveType.Cube),
                ("placeholder_cp2", "Hidden Clue",
                    "You found a hidden clue on the path! Keep paying attention to details as you head toward the next station.",
                    DiscoverableKind.Clue, new Color(1f, 0.82f, 0.2f), PrimitiveType.Sphere),
                ("placeholder_cp3", "Hidden Key",
                    "You collected a shining Key! Finish the final checkpoint to unlock the mission finale.",
                    DiscoverableKind.Key, new Color(0.35f, 0.95f, 0.55f), PrimitiveType.Cylinder),
            };

            for (int cp = 1; cp <= 3; cp++)
            {
                bool hasForCp = false;
                for (int i = 0; i < discoverables.Count; i++)
                {
                    if (discoverables[i] != null && discoverables[i].CheckpointIndex == cp)
                    {
                        hasForCp = true;
                        break;
                    }
                }
                if (hasForCp) continue;

                CheckpointStation anchor = null;
                for (int s = 0; s < stations.Length; s++)
                {
                    if (stations[s] != null && stations[s].checkpointIndex == cp)
                    {
                        anchor = stations[s];
                        break;
                    }
                }
                if (anchor == null) continue;

                var d = placeholderDefs[cp - 1];
                var go = GameObject.CreatePrimitive(d.shape);
                go.name = worldId + "_" + d.suffix;

                // Random offset around the checkpoint station on ground level
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(2.4f, 4.2f);
                Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                Vector3 pos = anchor.transform.position + offset;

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

                var defaultCol = go.GetComponent<Collider>();
                if (defaultCol != null) DestroyImmediate(defaultCol);
                var trigger = go.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 1.5f;

                var rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    var mat = new Material(rend.sharedMaterial);
                    mat.color = d.color;
                    rend.material = mat;
                }

                var item = go.AddComponent<WorldDiscoverable>();
                item.ConfigureRuntime(mId + "_" + d.suffix, d.title, d.msg, d.kind, 0, 5, cp);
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
