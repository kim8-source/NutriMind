using System.Collections.Generic;
using NutriMind.Core;
using UnityEngine;

namespace NutriMind.Gameplay
{
    /// <summary>
    /// Renders an animated line of glowing 3D chevron arrows (>>>) along the ground
    /// guiding the player toward their next objective (discoverable clue or checkpoint station).
    /// </summary>
    public class ChevronPathGuide : MonoBehaviour
    {
        [Header("Guide Settings")]
        [SerializeField] int chevronCount = 7;
        [SerializeField] float spacing = 1.9f;
        [SerializeField] float startOffsetFromPlayer = 1.6f;
        [SerializeField] float groundOffset = 0.16f;
        [SerializeField] Color chevronColor = new Color(0.15f, 0.9f, 1f, 0.92f);

        Transform playerTransform;
        CheckpointStation[] stations;
        readonly List<WorldDiscoverable> discoverables = new List<WorldDiscoverable>();
        readonly List<Transform> chevrons = new List<Transform>();
        readonly List<Material> chevronMaterials = new List<Material>();
        bool guideEnabled;

        public void Initialize(Transform player, CheckpointStation[] worldStations, List<WorldDiscoverable> worldDiscoverables)
        {
            playerTransform = player;
            stations = worldStations;
            discoverables.Clear();
            if (worldDiscoverables != null) discoverables.AddRange(worldDiscoverables);
            EnsureChevronPool();
            if (!guideEnabled) SetAllActive(false);
        }

        public void SetGuideEnabled(bool enabled)
        {
            guideEnabled = enabled;
            if (!guideEnabled) SetAllActive(false);
        }

        void EnsureChevronPool()
        {
            if (chevrons.Count > 0) return;

            for (int i = 0; i < chevronCount; i++)
            {
                var root = new GameObject("Chevron_" + i);
                root.transform.SetParent(transform, false);

                var mat = CreateChevronMaterial();
                chevronMaterials.Add(mat);

                // Build a crisp ">" chevron from two angled thin boxes lying flat
                CreateWing(root.transform, new Vector3(-0.22f, 0f, -0.14f), 38f, mat);
                CreateWing(root.transform, new Vector3(0.22f, 0f, -0.14f), -38f, mat);

                root.SetActive(false);
                chevrons.Add(root.transform);
            }
        }

        static void CreateWing(Transform parent, Vector3 localPos, float yRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
            go.transform.localScale = new Vector3(0.12f, 0.04f, 0.56f);

            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        Material CreateChevronMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = chevronColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", chevronColor * 1.4f);
            return mat;
        }

        void Update()
        {
            if (!guideEnabled)
            {
                SetAllActive(false);
                return;
            }

            if (playerTransform == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
                if (playerTransform == null) return;
            }

            Transform target = ResolveCurrentTarget();
            if (target == null)
            {
                SetAllActive(false);
                return;
            }

            Vector3 toTarget = target.position - playerTransform.position;
            toTarget.y = 0f;
            float totalDist = toTarget.magnitude;

            if (totalDist < 2.2f)
            {
                SetAllActive(false);
                return;
            }

            Vector3 dir = toTarget / totalDist;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            float animScroll = Mathf.Repeat(Time.time * 2.2f, 1f);

            for (int i = 0; i < chevrons.Count; i++)
            {
                float distAlong = startOffsetFromPlayer + (i + animScroll) * spacing;
                if (distAlong >= totalDist - 1.1f)
                {
                    chevrons[i].gameObject.SetActive(false);
                    continue;
                }

                Vector3 pos = playerTransform.position + dir * distAlong;
                if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pos.y = hit.point.y + groundOffset;
                }
                else
                {
                    pos.y = playerTransform.position.y + groundOffset;
                }

                chevrons[i].position = pos;
                chevrons[i].rotation = rot;

                // Subtle forward wave scale
                float wave = 0.85f + 0.25f * Mathf.Sin(Time.time * 5f - i * 0.75f);
                chevrons[i].localScale = new Vector3(wave, 1f, wave);
                chevrons[i].gameObject.SetActive(true);
            }
        }

        Transform ResolveCurrentTarget()
        {
            var session = GameSession.Instance;
            var mission = session != null ? session.CurrentMission : null;

            // 1. Find the next uncompleted checkpoint
            CheckpointStation nextStation = null;
            if (stations != null && mission != null && session != null)
            {
                int bestCp = int.MaxValue;
                for (int i = 0; i < stations.Length; i++)
                {
                    if (stations[i] == null) continue;
                    if (!session.IsCheckpointCompleted(mission, stations[i].checkpointIndex)
                        && stations[i].checkpointIndex < bestCp)
                    {
                        bestCp = stations[i].checkpointIndex;
                        nextStation = stations[i];
                    }
                }
            }

            // 2. If there's an uncollected clue closer or needed before reaching that checkpoint, guide to nearest clue first
            if (nextStation != null)
            {
                int collected = 0;
                WorldDiscoverable nearestClue = null;
                float bestClueDist = float.MaxValue;

                for (int i = 0; i < discoverables.Count; i++)
                {
                    var d = discoverables[i];
                    if (d == null) continue;
                    if (d.IsCollected)
                    {
                        collected++;
                        continue;
                    }
                    if (d.gameObject.activeInHierarchy && d.CanInteract)
                    {
                        float dist = (d.transform.position - playerTransform.position).sqrMagnitude;
                        if (dist < bestClueDist)
                        {
                            bestClueDist = dist;
                            nearestClue = d;
                        }
                    }
                }

                // Point to nearest clue if the player still needs clues for the next checkpoint tier
                if (nearestClue != null && collected < nextStation.checkpointIndex)
                {
                    return nearestClue.transform;
                }

                return nextStation.transform;
            }

            return null;
        }

        void SetAllActive(bool active)
        {
            for (int i = 0; i < chevrons.Count; i++)
            {
                if (chevrons[i] != null && chevrons[i].gameObject.activeSelf != active)
                {
                    chevrons[i].gameObject.SetActive(active);
                }
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < chevronMaterials.Count; i++)
            {
                if (chevronMaterials[i] != null) Destroy(chevronMaterials[i]);
            }
        }
    }
}
