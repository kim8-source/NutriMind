using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using NutriMind.Data;

namespace NutriMind.Interface
{
    // Four-option question panel with instant feedback (your "QuizQuestionPanel" + "FeedbackPanel" in one).
    // One attempt per question; the correct answer is revealed with the feedback text from your documents.
    public class QuizPanel : PanelBase
    {
        [SerializeField] TMP_Text progressText;      // "Question 3 of 5"
        [SerializeField] TMP_Text questionText;
        [SerializeField] Button[] optionButtons;     // 4 buttons, in order A B C D
        [SerializeField] TMP_Text[] optionLabels;    // the 4 button labels, same order
        [SerializeField] GameObject feedbackRoot;    // hidden until an answer is chosen
        [SerializeField] TMP_Text feedbackText;
        [SerializeField] TMP_Text nextLabel;
        [SerializeField] Button nextButton;

        [Header("Answer colours")]
        [SerializeField] Color correctColor = new Color(0.55f, 0.85f, 0.45f);
        [SerializeField] Color wrongColor = new Color(0.95f, 0.50f, 0.45f);
        [SerializeField] int maxAttemptsPerQuestion = 2;

        public List<QuestionResponse> Responses { get; private set; }
        public int CorrectCount { get; private set; }

        IList<QuestionData> questions;
        int index;
        int attemptsOnCurrent;
        bool answered;
        Color[] normalColors;

        void Awake()
        {
            Responses = new List<QuestionResponse>();
            normalColors = new Color[optionButtons.Length];

            for (int i = 0; i < optionButtons.Length; i++)
            {
                int captured = i;
                normalColors[i] = optionButtons[i].targetGraphic.color;
                optionButtons[i].onClick.AddListener(() => Choose(captured));
            }
            if (nextButton != null) nextButton.onClick.AddListener(Next);
            if (feedbackRoot != null) feedbackRoot.SetActive(false);
        }

        public void Show(IList<QuestionData> items)
        {
            Open();
            questions = items;
            index = 0;
            CorrectCount = 0;
            Responses = new List<QuestionResponse>();
            ShowQuestion();
        }

        void ShowQuestion()
        {
            QuestionData q = questions[index];
            answered = false;
            attemptsOnCurrent = 0;

            progressText.text = "Question " + (index + 1) + " of " + questions.Count;
            questionText.text = q.text;
            if (feedbackRoot != null) feedbackRoot.SetActive(false);

            for (int i = 0; i < optionButtons.Length; i++)
            {
                bool hasOption = q.options != null && i < q.options.Length;
                optionButtons[i].gameObject.SetActive(hasOption);
                if (!hasOption) continue;

                optionButtons[i].interactable = true;
                optionLabels[i].text = ((char)('A' + i)).ToString() + ". " + q.options[i];
                optionButtons[i].targetGraphic.color = normalColors[i];
            }
        }

        void Choose(int chosen)
        {
            if (answered) return;

            QuestionData q = questions[index];
            bool correct = chosen == q.correctIndex;

            if (!correct)
            {
                attemptsOnCurrent++;
                optionButtons[chosen].targetGraphic.color = wrongColor;
                optionButtons[chosen].interactable = false;

                int remaining = Mathf.Max(0, maxAttemptsPerQuestion - attemptsOnCurrent);
                if (remaining > 0)
                {
                    SweetAlertPopup.ShowError(
                        "Not Quite",
                        $"That's not the right answer. Try again!\n\nRemaining attempts: {remaining}",
                        null,
                        "Try Again"
                    );
                    return;
                }
            }

            answered = true;
            if (correct) CorrectCount++;

            Responses.Add(new QuestionResponse
            {
                questionId = q.id,
                selectedIndex = chosen,
                correct = correct,
                questionText = q.text,
                selectedAnswer = OptionText(q, chosen),
                correctAnswer = OptionText(q, q.correctIndex)
            });

            if (q.correctIndex >= 0 && q.correctIndex < optionButtons.Length)
            {
                optionButtons[q.correctIndex].targetGraphic.color = correctColor;
            }

            string fb = !string.IsNullOrEmpty(q.feedback) ? q.feedback : q.explanation;
            string btnLabel = index >= questions.Count - 1 ? "Finish" : "Next";
            if (feedbackRoot != null) feedbackRoot.SetActive(false);

            if (correct)
                SweetAlertPopup.ShowSuccess("Correct!", fb, Next, btnLabel);
            else
                SweetAlertPopup.ShowError("Out of Attempts (0 left)", fb, Next, btnLabel);
        }

        void Next()
        {
            index++;
            if (index >= questions.Count) Close();
            else ShowQuestion();
        }

        static string OptionText(QuestionData q, int optionIndex)
        {
            return q.options != null && optionIndex >= 0 && optionIndex < q.options.Length ? q.options[optionIndex] : "";
        }
    }
}
