using System;
using System.Collections.Generic;
using NutriMind.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutriMind.Interface
{
    /// <summary>
    /// NutriMind "Test the Mind" challenge modal: serves randomized brain-teaser questions
    /// where correct answers award +5 points and wrong answers subtract -3 points!
    /// </summary>
    public class MindChallengePanel : MonoBehaviour
    {
        struct MindQuestion
        {
            public string prompt;
            public string[] options;
            public int correctIndex;
            public string explanation;
        }

        static MindChallengePanel s_Instance;

        const int RewardPerCorrect = 5;
        const int PenaltyPerWrong = 3;
        const int QuestionsPerRun = 3;

        CanvasGroup backdropGroup;
        RectTransform cardRect;
        CanvasGroup cardGroup;
        TMP_Text headerText;
        TMP_Text stakeText;
        TMP_Text questionText;
        Button[] optionButtons;
        TMP_Text[] optionLabels;
        TMP_FontAsset bodyFont;
        TMP_FontAsset boldFont;

        readonly List<MindQuestion> runQuestions = new List<MindQuestion>();
        int currentIndex;
        int correctCount;
        int netPoints;
        bool locked;
        Action onFinishedCallback;

        static readonly MindQuestion[] QuestionPool = new MindQuestion[]
        {
            new MindQuestion {
                prompt = "Which sentence uses a fact rather than an opinion?",
                options = new[] { "Reading is the best hobby ever.", "Water boils at 100°C at sea level.", "Mango ice cream tastes amazing.", "Dogs are cuter than cats." },
                correctIndex = 1,
                explanation = "100°C boiling point can be measured and proven."
            },
            new MindQuestion {
                prompt = "Which food group gives your body the quickest energy for running and playing?",
                options = new[] { "Carbohydrates (rice, bread, oats)", "Pure table salt", "Plain drinking water", "Food coloring" },
                correctIndex = 0,
                explanation = "Carbohydrates are the body's main fuel for movement."
            },
            new MindQuestion {
                prompt = "If an ice cube melts into water in a warm room, what kind of change is that?",
                options = new[] { "Chemical change", "Physical change", "Nuclear change", "Permanent burn" },
                correctIndex = 1,
                explanation = "Melting changes state from solid to liquid without forming a new substance."
            },
            new MindQuestion {
                prompt = "Which word is a synonym for 'evidence' when checking a story or article?",
                options = new[] { "Guess", "Proof", "Rumor", "Opinion" },
                correctIndex = 1,
                explanation = "Evidence means facts or proof that support a claim."
            },
            new MindQuestion {
                prompt = "Which habit helps keep your mind sharp before studying?",
                options = new[] { "Skipping sleep all night", "Drinking water and resting well", "Eating only candy", "Never taking breaks" },
                correctIndex = 1,
                explanation = "Hydration and proper sleep improve focus and memory."
            },
            new MindQuestion {
                prompt = "Which source is MOST reliable for a science report about eagles?",
                options = new[] { "An unsigned comment online", "A peer-reviewed wildlife encyclopedia", "A fictional comic book", "A random rumor" },
                correctIndex = 1,
                explanation = "Wildlife encyclopedias verify facts with experts."
            },
            new MindQuestion {
                prompt = "What gas do plants take in from the air to make their own food?",
                options = new[] { "Carbon dioxide", "Helium", "Neon", "Nitrogen only" },
                correctIndex = 0,
                explanation = "Plants use carbon dioxide, water, and sunlight in photosynthesis."
            },
            new MindQuestion {
                prompt = "If all squares are rectangles, and every rectangle has 4 right angles, what must a square have?",
                options = new[] { "3 right angles", "4 right angles", "5 sides", "Curved corners" },
                correctIndex = 1,
                explanation = "By logical deduction, every square also has 4 right angles."
            },
            new MindQuestion {
                prompt = "Which nutrient helps build and repair muscles after exercise?",
                options = new[] { "Protein", "Artificial sweetener", "Carbonation", "Food dye" },
                correctIndex = 0,
                explanation = "Proteins (eggs, fish, beans, meat) repair and build muscle tissue."
            },
            new MindQuestion {
                prompt = "In a story, what is the 'climax'?",
                options = new[] { "The author's name", "The most exciting turning point", "The page number", "The glossary" },
                correctIndex = 1,
                explanation = "The climax is the peak turning point of a story's conflict."
            }
        };

        public static void StartChallenge(Action onFinished = null)
        {
            SweetAlertPopup.ShowConfirm(
                "NutriMind Challenge",
                $"Test your mind with {QuestionsPerRun} randomized questions!\n\nCorrect: +{RewardPerCorrect} Points\nWrong: -{PenaltyPerWrong} Points",
                () => StartDirect(onFinished),
                () => onFinished?.Invoke(),
                "Accept!",
                "Not Now"
            );
        }

        public static void StartDirect(Action onFinished = null)
        {
            EnsureInstance();
            if (s_Instance != null) s_Instance.BeginRun(onFinished);
            else onFinished?.Invoke();
        }

        static void EnsureInstance()
        {
            if (s_Instance != null) return;
            var go = new GameObject("MindChallengePanel");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<MindChallengePanel>();
            s_Instance.BuildUI();
            go.SetActive(false);
        }

        void BuildUI()
        {
            FindFonts();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 460;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            var backdropGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            backdropGo.transform.SetParent(transform, false);
            var bRt = backdropGo.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            backdropGo.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.7f);
            backdropGroup = backdropGo.GetComponent<CanvasGroup>();

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            cardGo.transform.SetParent(backdropGo.transform, false);
            cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(980f, 680f);
            cardGo.GetComponent<Image>().color = Color.white;
            cardGroup = cardGo.GetComponent<CanvasGroup>();

            headerText = MakeText("Header", cardGo.transform, new Vector2(0.06f, 0.85f), new Vector2(0.6f, 0.96f), 32f, true, new Color32(59, 130, 246, 255), TextAlignmentOptions.MidlineLeft);
            stakeText = MakeText("Stake", cardGo.transform, new Vector2(0.6f, 0.85f), new Vector2(0.94f, 0.96f), 26f, true, new Color32(220, 38, 38, 255), TextAlignmentOptions.MidlineRight);
            stakeText.text = $"+{RewardPerCorrect} / -{PenaltyPerWrong} PTS";

            questionText = MakeText("Question", cardGo.transform, new Vector2(0.06f, 0.62f), new Vector2(0.94f, 0.84f), 32f, true, new Color32(30, 41, 59, 255), TextAlignmentOptions.Center);

            optionButtons = new Button[4];
            optionLabels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float yTop = 0.57f - i * 0.135f;
                float yBot = yTop - 0.115f;

                var btnGo = new GameObject("Option_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(cardGo.transform, false);
                var rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.07f, yBot);
                rt.anchorMax = new Vector2(0.93f, yTop);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                var img = btnGo.GetComponent<Image>();
                img.color = new Color32(241, 245, 249, 255);

                var btn = btnGo.GetComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() => Answer(idx));
                optionButtons[i] = btn;

                optionLabels[i] = MakeText("Label", btnGo.transform, Vector2.zero, Vector2.one, 26f, false, new Color32(30, 41, 59, 255), TextAlignmentOptions.MidlineLeft);
                optionLabels[i].margin = new Vector4(24f, 0f, 16f, 0f);
            }
        }

        TMP_Text MakeText(string objName, Transform parent, Vector2 aMin, Vector2 aMax, float size, bool bold, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var txt = go.GetComponent<TextMeshProUGUI>();
            if (bold && boldFont != null) txt.font = boldFont;
            else if (bodyFont != null) txt.font = bodyFont;
            txt.fontSize = size;
            if (bold) txt.fontStyle = FontStyles.Bold;
            txt.color = color;
            txt.alignment = align;
            txt.enableWordWrapping = true;
            return txt;
        }

        void BeginRun(Action onFinished)
        {
            onFinishedCallback = onFinished;
            runQuestions.Clear();

            var poolCopy = new List<MindQuestion>(QuestionPool);
            for (int i = poolCopy.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = poolCopy[i];
                poolCopy[i] = poolCopy[j];
                poolCopy[j] = tmp;
            }

            int count = Mathf.Min(QuestionsPerRun, poolCopy.Count);
            for (int i = 0; i < count; i++) runQuestions.Add(poolCopy[i]);

            currentIndex = 0;
            correctCount = 0;
            netPoints = 0;
            if (GameSession.Instance != null) GameSession.Instance.BeginMindChallengeRun();
            gameObject.SetActive(true);

            LeanTween.cancel(backdropGroup.gameObject);
            LeanTween.cancel(cardRect.gameObject);
            backdropGroup.alpha = 0f;
            cardGroup.alpha = 0f;
            cardRect.localScale = Vector3.one * 0.8f;

            LeanTween.alphaCanvas(backdropGroup, 1f, 0.18f).setIgnoreTimeScale(true);
            LeanTween.alphaCanvas(cardGroup, 1f, 0.2f).setIgnoreTimeScale(true);
            LeanTween.scale(cardRect.gameObject, Vector3.one, 0.28f).setEaseOutBack().setIgnoreTimeScale(true);

            RenderQuestion();
        }

        void RenderQuestion()
        {
            locked = false;
            var q = runQuestions[currentIndex];
            headerText.text = $"Mind Challenge {currentIndex + 1}/{runQuestions.Count}";
            questionText.text = q.prompt;

            for (int i = 0; i < 4; i++)
            {
                bool has = q.options != null && i < q.options.Length;
                optionButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                optionLabels[i].text = $"{(char)('A' + i)}. {q.options[i]}";
            }
        }

        void Answer(int chosen)
        {
            if (locked) return;
            locked = true;

            var q = runQuestions[currentIndex];
            bool isCorrect = chosen == q.correctIndex;
            int delta = isCorrect ? RewardPerCorrect : -PenaltyPerWrong;
            if (isCorrect) correctCount++;

            int applied = GameSession.Instance != null
                ? GameSession.Instance.RecordMindChallengeAnswer(isCorrect, delta)
                : delta;
            netPoints += applied;

            if (isCorrect)
            {
                SweetAlertPopup.ShowSuccess($"Correct! +{RewardPerCorrect} PTS", q.explanation, Advance, "Next");
            }
            else
            {
                SweetAlertPopup.ShowError($"Wrong! -{PenaltyPerWrong} PTS", $"{q.explanation}\n\n(You lost {PenaltyPerWrong} points!)", Advance, "Next");
            }
        }

        void Advance()
        {
            currentIndex++;
            if (currentIndex < runQuestions.Count)
            {
                RenderQuestion();
                return;
            }

            gameObject.SetActive(false);
            if (GameSession.Instance != null) GameSession.Instance.EndMindChallengeRun();
            string netStr = netPoints >= 0 ? $"+{netPoints}" : netPoints.ToString();
            string summary = $"Score: {correctCount} / {runQuestions.Count}\nNet Points: {netStr} PTS";
            if (netPoints >= 0)
                SweetAlertPopup.ShowSuccess("Mind Challenge Complete!", summary, () => onFinishedCallback?.Invoke());
            else
                SweetAlertPopup.ShowError("Mind Challenge Complete!", summary, () => onFinishedCallback?.Invoke());
        }

        void FindFonts()
        {
            TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] == null || loaded[i].name.IndexOf("Fredoka", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (loaded[i].name.IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0) boldFont = loaded[i];
                else if (bodyFont == null) bodyFont = loaded[i];
            }
            if (boldFont == null) boldFont = bodyFont;
        }
    }
}
