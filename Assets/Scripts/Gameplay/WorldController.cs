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

        [Header("Obstacle Groups (Optional)")]
        [Tooltip("Parent GameObjects for each obstacle in order (Element 0 = Obstacle 1, Element 1 = Obstacle 2, Element 2 = Obstacle 3). Only the active obstacle's GameObject is shown.")]
        [SerializeField] GameObject[] obstacleStageGroups;

        [Header("Playground (Per-World Configurable)")]
        [Tooltip("World positions for the 3D playgrounds (8 kids spawn near each).")]
        [SerializeField] Vector3[] playgroundPositions = new Vector3[]
        {
            new Vector3(90f, 1.6f, 40f),
            new Vector3(7f, 1.6f, 50f)
        };
        [Tooltip("Optional empty Transforms to override playground positions per scene.")]
        [SerializeField] Transform[] playgroundAnchors;

        [Header("UI references")]
        [SerializeField] HUDController hud;
        [SerializeField] MissionIntroPanel introPanel;
        [SerializeField] ActivityPanel finalChallengePanel;
        [SerializeField] RewardPanel rewardPanel;

        MissionData mission;
        bool busy;
        int clearedObstacleStage;
        ChevronPathGuide pathGuide;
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
            SetupWorldEnhancements();

            hud.SetMission(mission);
            hud.Refresh(mission);

            busy = true;
            player.InputEnabled = false;
            introPanel.Show(mission);
            yield return new WaitUntil(() => introPanel.IsDone);

            yield return TryShowFirstTimeTutorial(session);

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
            RefreshObstacleGroups();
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

            // Only spawn default placeholders if the current mission has no manually placed discoverables.
            int activeMissionDiscoverables = 0;
            for (int i = 0; i < discoverables.Count; i++)
            {
                if (discoverables[i] != null && discoverables[i].MatchesCurrentMission())
                    activeMissionDiscoverables++;
            }
            if (activeMissionDiscoverables == 0)
            {
                SpawnMissingCheckpointPlaceholders();
            }

            AssignDefaultObstacleStages();
            RefreshObstacleGroups();
            RefreshDiscoverables();
            RefreshBarriers(false);
        }

        void AssignDefaultObstacleStages()
        {
            var missionList = new List<WorldDiscoverable>();
            for (int i = 0; i < discoverables.Count; i++)
            {
                if (discoverables[i] != null && discoverables[i].MatchesCurrentMission())
                    missionList.Add(discoverables[i]);
            }

            bool isLiteraQuest = worldId == WorldCatalog.Eng;
            for (int i = 0; i < missionList.Count; i++)
            {
                if (missionList[i].RequiredObstacleStage > 0) continue;

                if (isLiteraQuest)
                {
                    // LiteraQuest: obstacle 1 -> 1st clue, obstacle 2 -> 2nd clue, obstacle 3 -> 3rd clue
                    missionList[i].RequiredObstacleStage = Mathf.Min(i + 1, 3);
                }
                else
                {
                    // SciVenture & HealthQuest: obstacle 1 -> 2 clues (CP1 & CP2), obstacle 2 -> 1 clue (CP3)
                    missionList[i].RequiredObstacleStage = i < 2 ? 1 : 2;
                }
            }
        }

        public void OnObstacleCleared(int stage, string message)
        {
            if (stage <= clearedObstacleStage) return;
            clearedObstacleStage = stage;

            // Hide cleared obstacle immediately and show LeanTween notice before starting the Mind Challenge
            RefreshObstacleGroups();
            busy = true;
            if (player != null) player.InputEnabled = false;

            SweetAlertPopup.ShowSuccess(
                "Obstacle Cleared!",
                "Great job! You completed the obstacle.\n\nComplete the NutriMind Challenge next to reveal your clues and arrow guide!",
                () =>
                {
                    MindChallengePanel.StartDirect(() =>
                    {
                        busy = false;
                        if (player != null) player.InputEnabled = true;

                        RefreshObstacleGroups();
                        RefreshDiscoverables();
                        if (hud != null)
                        {
                            if (mission != null) hud.Refresh(mission);
                            if (!string.IsNullOrEmpty(message)) hud.Toast(message);
                        }
                    });
                },
                "Start Challenge"
            );
        }

        void RefreshObstacleGroups()
        {
            int completedCps = (mission != null && GameSession.Instance != null)
                ? GameSession.Instance.CompletedCheckpointCount(mission)
                : 0;

            bool isLiteraQuest = worldId == WorldCatalog.Eng;
            int activeObstacleIndex = -1;
            bool showGuide = false;

            if (isLiteraQuest)
            {
                // LiteraQuest: 1 obstacle per checkpoint (CP1=0, CP2=1, CP3=2)
                if (completedCps < 3)
                {
                    if (clearedObstacleStage <= completedCps)
                        activeObstacleIndex = completedCps;
                    else
                        showGuide = true;
                }
            }
            else
            {
                // SciVenture & HealthQuest: Obstacle 1 (index 0) -> CP1 & CP2; Obstacle 2 (index 1) -> CP3
                if (completedCps < 2)
                {
                    if (clearedObstacleStage < 1)
                        activeObstacleIndex = 0;
                    else
                        showGuide = true;
                }
                else if (completedCps == 2)
                {
                    if (clearedObstacleStage < 2)
                        activeObstacleIndex = 1;
                    else
                        showGuide = true;
                }
            }

            if (obstacleStageGroups != null)
            {
                for (int i = 0; i < obstacleStageGroups.Length; i++)
                {
                    if (obstacleStageGroups[i] != null)
                    {
                        obstacleStageGroups[i].SetActive(i == activeObstacleIndex);
                    }
                }
            }

            if (pathGuide != null)
            {
                pathGuide.SetGuideEnabled(showGuide);
            }
        }

        void RefreshDiscoverables()
        {
            for (int i = 0; i < discoverables.Count; i++)
            {
                if (discoverables[i] != null)
                {
                    discoverables[i].RefreshState(clearedObstacleStage);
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
                if (discoverables[i] != null && discoverables[i].MatchesCurrentMission() && discoverables[i].IsCollected)
                    count++;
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

        void SetupWorldEnhancements()
        {
            // 1. Chevron path guide (hidden until current obstacle is cleared)
            pathGuide = GetComponent<ChevronPathGuide>();
            if (pathGuide == null) pathGuide = gameObject.AddComponent<ChevronPathGuide>();
            pathGuide.Initialize(player != null ? player.transform : null, stations, discoverables);

            // Sync obstacle visibility and guide state now that pathGuide is initialized
            RefreshObstacleGroups();

            // 1. Spawn playgrounds first so kids can scatter near each playground
            var spawnedPlaygrounds = new List<Vector3>();
            if (FindObjectsByType<SeesawAnimator>(FindObjectsSortMode.None).Length == 0)
            {
                spawnedPlaygrounds = SpawnPlaygroundProps();
            }

            // 2. Ambient primitive kids scattered near each playground (16 kids total: 8 per playground)
            if (FindObjectsByType<WanderingKidNPC>(FindObjectsSortMode.None).Length == 0)
            {
                SpawnAmbientKids(spawnedPlaygrounds);
            }
        }

        void SpawnAmbientKids(List<Vector3> playgroundCenters)
        {
            Color[] colors = new Color[]
            {
                new Color(0.25f, 0.65f, 0.95f),
                new Color(0.95f, 0.45f, 0.35f),
                new Color(0.35f, 0.85f, 0.45f),
                new Color(0.95f, 0.75f, 0.2f),
                new Color(0.72f, 0.42f, 0.95f),
                new Color(0.95f, 0.48f, 0.72f),
                new Color(0.2f, 0.82f, 0.78f),
                new Color(0.96f, 0.58f, 0.22f),
            };

            var centers = new List<Vector3>(playgroundCenters);
            if (centers.Count == 0)
            {
                if (playgroundPositions != null && playgroundPositions.Length > 0)
                    centers.AddRange(playgroundPositions);
                else if (player != null)
                    centers.Add(player.transform.position);
                else
                    centers.Add(Vector3.zero);
            }

            const int kidsPerPlayground = 8;
            int kidNumber = 0;
            for (int p = 0; p < centers.Count; p++)
            {
                for (int k = 0; k < kidsPerPlayground; k++)
                {
                    kidNumber++;
                    Vector3 pos = FindClearGroundPoint(centers[p], 5.5f, 16f);
                    var kidGo = new GameObject("AmbientKid_" + kidNumber);
                    kidGo.transform.position = pos;
                    var kid = kidGo.AddComponent<WanderingKidNPC>();
                    kid.ConfigureColor(colors[(kidNumber - 1) % colors.Length]);
                }
            }
        }

        Vector3 FindClearGroundPoint(Vector3 around, float minDist, float maxDist)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(minDist, maxDist);
                Vector3 candidate = around + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

                if (Physics.Raycast(candidate + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 24f, ~0, QueryTriggerInteraction.Ignore))
                {
                    candidate.y = hit.point.y;
                    if (!Physics.CheckSphere(candidate + Vector3.up * 0.85f, 0.55f, ~0, QueryTriggerInteraction.Collide))
                    {
                        return candidate;
                    }
                }
            }
            return around;
        }

        List<Vector3> SpawnPlaygroundProps()
        {
            var spawned = new List<Vector3>();

            if (playgroundAnchors != null && playgroundAnchors.Length > 0)
            {
                for (int i = 0; i < playgroundAnchors.Length; i++)
                {
                    if (playgroundAnchors[i] == null) continue;
                    Vector3 pos = playgroundAnchors[i].position;
                    PlaygroundBuilder.CreatePlayground(pos, playgroundAnchors[i].eulerAngles.y);
                    spawned.Add(pos);
                }
                if (spawned.Count > 0) return spawned;
            }

            if (playgroundPositions != null)
            {
                for (int i = 0; i < playgroundPositions.Length; i++)
                {
                    Vector3 pos = playgroundPositions[i];
                    PlaygroundBuilder.CreatePlayground(pos, i % 2 == 0 ? 0f : 20f);
                    spawned.Add(pos);
                }
            }
            return spawned;
        }

        void SpawnDefaultMindChallengeStation()
        {
            Vector3 basePos = player != null ? player.transform.position : Vector3.zero;
            Vector3 pos = basePos + new Vector3(-3.2f, 0f, 2.6f);
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y + 0.85f;
            }
            else
            {
                pos.y = basePos.y + 0.85f;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "NutriMind_ChallengeStation";
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.65f, 0.65f, 0.65f);
            go.transform.rotation = Quaternion.Euler(35f, 45f, 35f);

            var defaultCol = go.GetComponent<Collider>();
            if (defaultCol != null) DestroyImmediate(defaultCol);
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.2f;

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                var mat = new Material(rend.sharedMaterial);
                mat.color = new Color(0.55f, 0.25f, 0.95f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.55f, 0.25f, 0.95f) * 1.4f);
                rend.material = mat;
            }

            go.AddComponent<MindChallengeStation>();
        }

        IEnumerator TryShowFirstTimeTutorial(GameSession session)
        {
            string id = (session != null && !string.IsNullOrEmpty(session.StudentId)) ? session.StudentId : "guest";
            string key = "NutriMind_TutorialDone_" + id;
            if (PlayerPrefs.GetInt(key, 0) == 1) yield break;

            bool stepDone = false;
            SweetAlertPopup.ShowInfo(
                "Welcome! (1/3)",
                "Use the joystick to move around, tap or hold RUN to sprint, and tap JUMP to hop!",
                true,
                () => stepDone = true,
                "Next"
            );
            yield return new WaitUntil(() => stepDone);

            stepDone = false;
            SweetAlertPopup.ShowInfo(
                "Where to Go (2/3)",
                "Follow the glowing chevron arrows on the ground! Collect hidden clues to unlock barriers, then tap Interact at each Checkpoint station.",
                true,
                () => stepDone = true,
                "Next"
            );
            yield return new WaitUntil(() => stepDone);

            stepDone = false;
            SweetAlertPopup.ShowInfo(
                "Mind Challenges (3/3)",
                "Look for the purple NutriMind Challenge cube! Answer randomized questions to earn +5 bonus points — but watch out, wrong answers subtract -3 points!",
                true,
                () => stepDone = true,
                "Got It!"
            );
            yield return new WaitUntil(() => stepDone);

            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }
    }
}
