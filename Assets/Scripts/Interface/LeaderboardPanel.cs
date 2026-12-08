using System.Collections.Generic;
using NutriMind.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutriMind.Interface
{
    /// <summary>
    /// Self-contained LeanTween Leaderboard modal displaying ranked students from LeaderboardService.
    /// No scene prefab setup required — call LeaderboardPanel.Show() from MenuNavigation.ShowLeaderboard().
    /// </summary>
    public class LeaderboardPanel : MonoBehaviour
    {
        static LeaderboardPanel s_Instance;
        static int s_RequestCount;

        CanvasGroup backdropGroup;
        RectTransform cardRect;
        CanvasGroup cardGroup;
        Transform listContent;
        TMP_FontAsset bodyFont;
        TMP_FontAsset boldFont;

        static readonly Color GoldColor = new Color32(250, 204, 21, 255);
        static readonly Color SilverColor = new Color32(203, 213, 225, 255);
        static readonly Color BronzeColor = new Color32(217, 119, 6, 255);
        static readonly Color CurrentUserRowColor = new Color32(219, 234, 254, 255);
        static readonly Color DefaultRowColor = new Color32(248, 250, 252, 255);

        public static void Show()
        {
            EnsureInstance();
            if (s_Instance == null) return;
            s_Instance.ShowInternal();
        }

        public static void Hide()
        {
            if (s_Instance == null || !s_Instance.gameObject.activeSelf) return;
            s_Instance.HideInternal();
        }

        static void EnsureInstance()
        {
            if (s_Instance != null) return;
            var go = new GameObject("LeaderboardPanel");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<LeaderboardPanel>();
            s_Instance.BuildUI();
            go.SetActive(false);
        }

        void BuildUI()
        {
            FindFonts();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            // Backdrop
            var backdropGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            backdropGo.transform.SetParent(transform, false);
            var backdropRt = backdropGo.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            backdropGo.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.65f);
            backdropGroup = backdropGo.GetComponent<CanvasGroup>();

            // Card
            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            cardGo.transform.SetParent(backdropGo.transform, false);
            cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(960f, 760f);
            cardGo.GetComponent<Image>().color = Color.white;
            cardGroup = cardGo.GetComponent<CanvasGroup>();

            // Title
            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.06f, 1f);
            titleRt.anchorMax = new Vector2(0.94f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -26f);
            titleRt.sizeDelta = new Vector2(0f, 68f);
            var titleTxt = titleGo.GetComponent<TextMeshProUGUI>();
            if (boldFont != null) titleTxt.font = boldFont;
            titleTxt.text = "Leaderboard Ranking";
            titleTxt.fontSize = 44f;
            titleTxt.fontStyle = FontStyles.Bold;
            titleTxt.color = new Color32(30, 41, 59, 255);
            titleTxt.alignment = TextAlignmentOptions.Center;

            // ScrollView
            var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGo.transform.SetParent(cardGo.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.05f, 0f);
            scrollRt.anchorMax = new Vector2(0.95f, 1f);
            scrollRt.offsetMin = new Vector2(0f, 118f);
            scrollRt.offsetMax = new Vector2(0f, -108f);
            scrollGo.GetComponent<Image>().color = new Color32(241, 245, 249, 255);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 16, 16);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = contentRt;
            scroll.viewport = scrollRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            listContent = contentGo.transform;

            // Close Button
            var closeGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(cardGo.transform, false);
            var closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0f);
            closeRt.anchorMax = new Vector2(0.5f, 0f);
            closeRt.pivot = new Vector2(0.5f, 0f);
            closeRt.anchoredPosition = new Vector2(0f, 26f);
            closeRt.sizeDelta = new Vector2(260f, 70f);
            var closeImg = closeGo.GetComponent<Image>();
            closeImg.color = new Color32(59, 130, 246, 255);
            var closeBtn = closeGo.GetComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(HideInternal);

            var closeLabelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            closeLabelGo.transform.SetParent(closeGo.transform, false);
            var closeLabelRt = closeLabelGo.GetComponent<RectTransform>();
            closeLabelRt.anchorMin = Vector2.zero;
            closeLabelRt.anchorMax = Vector2.one;
            closeLabelRt.offsetMin = Vector2.zero;
            closeLabelRt.offsetMax = Vector2.zero;
            var closeTxt = closeLabelGo.GetComponent<TextMeshProUGUI>();
            if (boldFont != null) closeTxt.font = boldFont;
            closeTxt.text = "Close";
            closeTxt.fontSize = 30f;
            closeTxt.fontStyle = FontStyles.Bold;
            closeTxt.color = Color.white;
            closeTxt.alignment = TextAlignmentOptions.Center;
        }

        void ShowInternal()
        {
            // Only the answer to the latest request is shown, in case the panel is reopened while one is loading.
            int request = ++s_RequestCount;
            RenderEntries(new List<LeaderboardEntry>(), "Loading the leaderboard...");
            LeaderboardService.GetLeaderboard((entries, notice) =>
            {
                if (this == null || request != s_RequestCount) return;
                RenderEntries(entries, notice);
            });
            gameObject.SetActive(true);

            LeanTween.cancel(backdropGroup.gameObject);
            LeanTween.cancel(cardRect.gameObject);
            backdropGroup.alpha = 0f;
            cardGroup.alpha = 0f;
            cardRect.localScale = Vector3.one * 0.78f;

            LeanTween.alphaCanvas(backdropGroup, 1f, 0.18f).setIgnoreTimeScale(true);
            LeanTween.alphaCanvas(cardGroup, 1f, 0.2f).setIgnoreTimeScale(true);
            LeanTween.scale(cardRect.gameObject, Vector3.one, 0.28f).setEaseOutBack().setIgnoreTimeScale(true);
        }

        void HideInternal()
        {
            if (!gameObject.activeSelf) return;
            LeanTween.cancel(backdropGroup.gameObject);
            LeanTween.cancel(cardRect.gameObject);

            LeanTween.alphaCanvas(backdropGroup, 0f, 0.14f).setIgnoreTimeScale(true);
            LeanTween.alphaCanvas(cardGroup, 0f, 0.14f).setIgnoreTimeScale(true);
            LeanTween.scale(cardRect.gameObject, Vector3.one * 0.85f, 0.14f)
                .setIgnoreTimeScale(true)
                .setOnComplete(() => { if (gameObject != null) gameObject.SetActive(false); });
        }

        void RenderEntries(List<LeaderboardEntry> entries, string notice)
        {
            for (int i = listContent.childCount - 1; i >= 0; i--)
            {
                Destroy(listContent.GetChild(i).gameObject);
            }

            if (!string.IsNullOrEmpty(notice)) CreateNotice(notice);

            for (int i = 0; i < entries.Count; i++)
            {
                // The server's rank lets tied learners share a number; local entries fall back to their position.
                CreateRow(entries[i].rank > 0 ? entries[i].rank : i + 1, entries[i]);
            }
        }

        void CreateNotice(string message)
        {
            var noticeGo = new GameObject("Notice", typeof(RectTransform), typeof(TextMeshProUGUI));
            noticeGo.transform.SetParent(listContent, false);
            noticeGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 64f);
            var noticeTxt = noticeGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) noticeTxt.font = bodyFont;
            noticeTxt.text = message;
            noticeTxt.fontSize = 22f;
            noticeTxt.color = new Color32(100, 116, 139, 255);
            noticeTxt.alignment = TextAlignmentOptions.Center;
            noticeTxt.enableWordWrapping = true;
        }

        void CreateRow(int rank, LeaderboardEntry entry)
        {
            var rowGo = new GameObject("Row_" + rank, typeof(RectTransform), typeof(Image));
            rowGo.transform.SetParent(listContent, false);
            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 78f);
            rowGo.GetComponent<Image>().color = entry.isCurrentUser ? CurrentUserRowColor : DefaultRowColor;

            // Rank badge
            var rankGo = new GameObject("Rank", typeof(RectTransform), typeof(TextMeshProUGUI));
            rankGo.transform.SetParent(rowGo.transform, false);
            var rankRt = rankGo.GetComponent<RectTransform>();
            rankRt.anchorMin = new Vector2(0f, 0f);
            rankRt.anchorMax = new Vector2(0.14f, 1f);
            rankRt.offsetMin = new Vector2(12f, 0f);
            rankRt.offsetMax = Vector2.zero;
            var rankTxt = rankGo.GetComponent<TextMeshProUGUI>();
            if (boldFont != null) rankTxt.font = boldFont;
            rankTxt.text = "#" + rank;
            rankTxt.fontSize = 30f;
            rankTxt.fontStyle = FontStyles.Bold;
            rankTxt.alignment = TextAlignmentOptions.Center;
            rankTxt.color = rank == 1 ? GoldColor : rank == 2 ? SilverColor : rank == 3 ? BronzeColor : new Color32(71, 85, 105, 255);

            // Name & Rank title
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameGo.transform.SetParent(rowGo.transform, false);
            var nameRt = nameGo.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.15f, 0f);
            nameRt.anchorMax = new Vector2(0.75f, 1f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            var nameTxt = nameGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) nameTxt.font = bodyFont;
            string gradeLabel = entry.grade > 0 ? $" • Grade {entry.grade}" : "";
            nameTxt.text = $"{entry.displayName}\n<size=20><color=#64748B>Lv.{entry.level} {entry.rankTitle}{gradeLabel}</color></size>";
            nameTxt.fontSize = 26f;
            nameTxt.color = new Color32(30, 41, 59, 255);
            nameTxt.alignment = TextAlignmentOptions.MidlineLeft;

            // Points
            var ptsGo = new GameObject("Points", typeof(RectTransform), typeof(TextMeshProUGUI));
            ptsGo.transform.SetParent(rowGo.transform, false);
            var ptsRt = ptsGo.GetComponent<RectTransform>();
            ptsRt.anchorMin = new Vector2(0.75f, 0f);
            ptsRt.anchorMax = new Vector2(1f, 1f);
            ptsRt.offsetMin = Vector2.zero;
            ptsRt.offsetMax = new Vector2(-18f, 0f);
            var ptsTxt = ptsGo.GetComponent<TextMeshProUGUI>();
            if (boldFont != null) ptsTxt.font = boldFont;
            ptsTxt.text = entry.points + " PTS";
            ptsTxt.fontSize = 28f;
            ptsTxt.fontStyle = FontStyles.Bold;
            ptsTxt.color = new Color32(22, 163, 74, 255);
            ptsTxt.alignment = TextAlignmentOptions.MidlineRight;
        }

        void FindFonts()
        {
            TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] == null || loaded[i].name.IndexOf("Fredoka", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (loaded[i].name.IndexOf("Bold", System.StringComparison.OrdinalIgnoreCase) >= 0) boldFont = loaded[i];
                else if (bodyFont == null) bodyFont = loaded[i];
            }
            if (boldFont == null) boldFont = bodyFont;
        }
    }
}
