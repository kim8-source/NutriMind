using System.Collections;
using TMPro;
using UnityEngine;
using NutriMind.Core;
using NutriMind.Data;

namespace NutriMind.Gameplay
{
    // One of the 3 learning stations in a world scene (CP1 garden, CP2 hall, CP3 library).
    // The SAME station prefab is reused for every mission; WorldController feeds it the content.
    public class CheckpointStation : MonoBehaviour, IInteractable
    {
        [Range(1, 3)] public int checkpointIndex = 1;

        [Header("Optional world-space visuals")]
        [SerializeField] TMP_Text signText;        // wooden sign: "Checkpoint 1 / Story Garden..."
        [SerializeField] TMP_Text npcNameText;     // name above the NPC
        [SerializeField] GameObject lockedMarker;
        [SerializeField] GameObject availableMarker;   // glowing book / "!" marker
        [SerializeField] GameObject completedMarker;

        [Header("NPC Animation")]
        [SerializeField] Animator npcAnimator;
        [Tooltip("-1 = Natural random/alternating Talk1 & Talk2 while speaking; 0 = Talk1 only; 1 = Talk2 only.")]
        [SerializeField] int talkVariant = -1;

        static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");
        static readonly int TalkVariantHash = Animator.StringToHash("TalkVariant");
        bool isTalking;
        Coroutine talkRoutine;

        public MissionData Mission { get; private set; }
        public CheckpointData Data { get; private set; }

        public string PromptText
        {
            get { return "Talk"; }
        }

        public bool CanInteract
        {
            get { return Data != null; }
        }

        public void Setup(MissionData mission, CheckpointData data)
        {
            Mission = mission;
            Data = data;

            if (signText != null) signText.text = "Checkpoint " + data.index + "\n" + data.title;
            if (npcNameText != null) npcNameText.text = data.npcName;

            Refresh();
        }

        public void Refresh()
        {
            if (Data == null || GameSession.Instance == null) return;

            GameSession session = GameSession.Instance;
            bool done = session.IsCheckpointCompleted(Mission, checkpointIndex);
            bool unlocked = session.IsCheckpointUnlocked(Mission, checkpointIndex);

            if (lockedMarker != null) lockedMarker.SetActive(!unlocked);
            if (availableMarker != null) availableMarker.SetActive(unlocked && !done);
            if (completedMarker != null) completedMarker.SetActive(done);
        }

        public void Interact()
        {
            if (WorldController.Instance != null) WorldController.Instance.StartCheckpoint(this);
        }

        public void SetTalking(bool talking)
        {
            if (npcAnimator == null) npcAnimator = ResolveNpcAnimator();
            if (npcAnimator == null) return;

            isTalking = talking;
            if (talkRoutine != null)
            {
                StopCoroutine(talkRoutine);
                talkRoutine = null;
            }

            if (!talking)
            {
                npcAnimator.SetBool(IsTalkingHash, false);
                npcAnimator.CrossFadeInFixedTime("Idle", 0.2f);
                return;
            }

            if (talkVariant >= 0)
            {
                int fixedVariant = talkVariant % 2;
                PlayTalkVariant(fixedVariant);
            }
            else
            {
                talkRoutine = StartCoroutine(TalkCycleRoutine());
            }
        }

        void PlayTalkVariant(int variant)
        {
            if (npcAnimator == null) return;
            npcAnimator.SetInteger(TalkVariantHash, variant);
            npcAnimator.SetBool(IsTalkingHash, true);
            npcAnimator.CrossFadeInFixedTime(variant == 0 ? "Talk1" : "Talk2", 0.25f);
        }

        IEnumerator TalkCycleRoutine()
        {
            int current = Random.Range(0, 2);
            int consecutiveSame = 0;

            while (isTalking && npcAnimator != null)
            {
                PlayTalkVariant(current);

                // Wait 1-2 natural gesture phrases before switching/repeating
                yield return new WaitForSecondsRealtime(Random.Range(3.2f, 5.5f));
                if (!isTalking) break;

                // ~70% chance to alternate to the other talk animation, or force switch after 2 in a row
                if (consecutiveSame >= 1 || Random.value < 0.7f)
                {
                    current = 1 - current;
                    consecutiveSame = 0;
                }
                else
                {
                    consecutiveSame++;
                }
            }

            talkRoutine = null;
        }

        static bool HasParameter(Animator anim, int hash)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return false;
            var ps = anim.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].nameHash == hash) return true;
            }
            return false;
        }

        Animator ResolveNpcAnimator()
        {
            Animator child = GetComponentInChildren<Animator>();
            if (child != null && HasParameter(child, IsTalkingHash)) return child;

            // Find the nearest NPC Animator using NPCAnimator.controller (has IsTalking parameter),
            // e.g. placed under Zone_StoryGarden, Zone_TruthHall, or Zone_WorldLibrary.
            Animator[] animators = FindObjectsByType<Animator>(FindObjectsSortMode.None);
            Animator best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator a = animators[i];
                if (a == null || a.GetComponentInParent<PlayerController>() != null)
                    continue;
                if (!HasParameter(a, IsTalkingHash))
                    continue;

                float dist = (a.transform.position - transform.position).sqrMagnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = a;
                }
            }
            return best ?? child;
        }
    }
}
