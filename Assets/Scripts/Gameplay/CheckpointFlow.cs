using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NutriMind.Core;
using NutriMind.Data;
using NutriMind.Interface;

namespace NutriMind.Gameplay
{
    // Runs one checkpoint from your Game Loop:
    // NPC talks -> Lesson -> Mini-game -> 5 questions with feedback -> Reward -> Save.
    // Every panel is a reusable prefab; only the content changes between missions and grades.
    public class CheckpointFlow : MonoBehaviour
    {
        [SerializeField] NPCDialoguePanel dialoguePanel;
        [SerializeField] LessonPanel lessonPanel;
        [SerializeField] ActivityPanel activityPanel;
        [SerializeField] QuizPanel quizPanel;
        [SerializeField] RewardPanel rewardPanel;

        public IEnumerator Run(MissionData mission, CheckpointData checkpoint, CheckpointStation station = null)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(checkpoint.npcOpening)) lines.Add(checkpoint.npcOpening);
            if (!string.IsNullOrEmpty(checkpoint.reading)) lines.Add(checkpoint.reading);
            if (lines.Count == 0) lines.Add("Let's begin!");

            // Allow stepping back from Lesson -> NPC Dialogue and Activity -> Lesson to re-read.
            int stage = 0;
            while (stage < 3)
            {
                if (stage == 0)
                {
                    if (station != null) station.SetTalking(true);
                    dialoguePanel.Show(checkpoint.npcName, lines);
                    yield return new WaitUntil(() => dialoguePanel.IsDone);
                    if (station != null) station.SetTalking(false);
                    stage = 1;
                }
                else if (stage == 1)
                {
                    lessonPanel.Show(checkpoint.title, checkpoint.lesson);
                    yield return new WaitUntil(() => lessonPanel.IsDone);
                    stage = lessonPanel.WentBack ? 0 : 2;
                }
                else if (stage == 2)
                {
                    activityPanel.ShowMiniGame(checkpoint.miniGame);
                    yield return new WaitUntil(() => activityPanel.IsDone);
                    stage = activityPanel.WentBack ? 1 : 3;
                }
            }

            // 4. Questions
            quizPanel.Show(checkpoint.questions);
            yield return new WaitUntil(() => quizPanel.IsDone);

            // 5. Save, then show the reward (no points/rewards if mission is already finished)
            bool alreadyFinishedMission = GameSession.Instance != null && GameSession.Instance.IsFinalChallengeComplete(mission);
            var responses = new List<QuestionResponse>(quizPanel.Responses);
            int points = GameSession.Instance.CompleteCheckpoint(mission, checkpoint, responses);

            string rewardTitle = alreadyFinishedMission ? "Checkpoint Replayed!" : "Checkpoint Complete!";
            string rewardName = alreadyFinishedMission ? "" : checkpoint.rewardName;
            rewardPanel.Show(rewardTitle, rewardName, points, "Continue");
            yield return new WaitUntil(() => rewardPanel.IsDone);
        }
    }
}
