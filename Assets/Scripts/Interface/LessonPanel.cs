using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutriMind.Interface
{
    // Lesson card. Put bodyText inside a Scroll View if lessons can be long.
    public class LessonPanel : PanelBase
    {
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] Button continueButton;
        [SerializeField] Button previousButton;

        public bool WentBack { get; private set; }

        void Awake()
        {
            if (previousButton == null)
            {
                previousButton = (transform.Find("Card/PreviousButton")
                    ?? transform.Find("PreviousButton")
                    ?? transform.Find("Card/BackButton")
                    ?? transform.Find("BackButton"))?.GetComponent<Button>();
            }

            if (continueButton != null)
            {
                continueButton.onClick.AddListener(() =>
                {
                    WentBack = false;
                    Close();
                });
            }
            if (previousButton != null)
            {
                previousButton.onClick.AddListener(() =>
                {
                    WentBack = true;
                    Close();
                });
            }
        }

        public void Show(string title, string lesson)
        {
            WentBack = false;
            Open();
            titleText.text = title;
            bodyText.text = lesson;
        }
    }
}
