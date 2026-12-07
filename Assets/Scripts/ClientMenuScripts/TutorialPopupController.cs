using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI
{
    /// <summary>
    /// Controls a tutorial panel authored in the MultiplayerLobby scene.
    /// This component only changes visibility and displayed illustration; it never creates UI.
    /// </summary>
    public sealed class TutorialPopupController : MonoBehaviour
    {
        [Header("Scene-authored tutorial UI")]
        [SerializeField] private GameObject popupRoot;
        [SerializeField] private GameObject[] pages;
        [SerializeField] private Image[] pageIndicators;
        [SerializeField] private Text pageCounter;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;

        [Header("Page 5 illustration gallery")]
        [SerializeField] private Button[] galleryButtons;
        [SerializeField] private Image galleryImage;
        [SerializeField] private Text galleryCaption;
        [SerializeField] private Sprite[] gallerySprites;
        [SerializeField] private string[] galleryCaptions;

        [Header("Indicator colors")]
        [SerializeField] private Color activeIndicator = new Color32(75, 54, 38, 255);
        [SerializeField] private Color inactiveIndicator = new Color32(255, 255, 255, 255);
        [SerializeField] private Color selectedGalleryColor = new Color32(255, 190, 82, 255);
        [SerializeField] private Color normalGalleryColor = new Color32(239, 208, 163, 255);

        private int currentPage;
        private int currentGalleryImage;
        private UnityAction previousAction;
        private UnityAction nextAction;
        private UnityAction closeAction;
        private UnityAction[] galleryActions;

        /// <summary>
        /// Called by the editor scene builder. References point to objects already saved in the scene.
        /// </summary>
        public void ConfigureSceneReferences(
            GameObject root,
            GameObject[] pageRoots,
            Image[] indicators,
            Text counter,
            Button previous,
            Button next,
            Button close,
            Button[] galleryTabs,
            Image illustration,
            Text caption,
            Sprite[] illustrations,
            string[] captions)
        {
            popupRoot = root;
            pages = pageRoots;
            pageIndicators = indicators;
            pageCounter = counter;
            previousButton = previous;
            nextButton = next;
            closeButton = close;
            galleryButtons = galleryTabs;
            galleryImage = illustration;
            galleryCaption = caption;
            gallerySprites = illustrations;
            galleryCaptions = captions;
        }

        private void Awake()
        {
            if (popupRoot == null || pages == null || pages.Length == 0)
            {
                Debug.LogError("TutorialPopupController needs the scene-authored tutorial UI references assigned.", this);
                enabled = false;
                return;
            }

            BindButtons();
            popupRoot.SetActive(true);
            ShowPage(0);
        }

        private void OnDestroy()
        {
            if (previousButton != null && previousAction != null) previousButton.onClick.RemoveListener(previousAction);
            if (nextButton != null && nextAction != null) nextButton.onClick.RemoveListener(nextAction);
            if (closeButton != null && closeAction != null) closeButton.onClick.RemoveListener(closeAction);

            if (galleryButtons == null || galleryActions == null) return;
            for (var i = 0; i < galleryButtons.Length && i < galleryActions.Length; i++)
                if (galleryButtons[i] != null && galleryActions[i] != null)
                    galleryButtons[i].onClick.RemoveListener(galleryActions[i]);
        }

        private void BindButtons()
        {
            previousAction = ShowPreviousPage;
            nextAction = ShowNextPage;
            closeAction = CloseTutorial;
            if (previousButton != null) previousButton.onClick.AddListener(previousAction);
            if (nextButton != null) nextButton.onClick.AddListener(nextAction);
            if (closeButton != null) closeButton.onClick.AddListener(closeAction);

            if (galleryButtons == null) return;
            galleryActions = new UnityAction[galleryButtons.Length];
            for (var i = 0; i < galleryButtons.Length; i++)
            {
                var imageIndex = i;
                galleryActions[i] = () => ShowGalleryImage(imageIndex);
                if (galleryButtons[i] != null) galleryButtons[i].onClick.AddListener(galleryActions[i]);
            }
        }

        private void ShowPreviousPage()
        {
            if (currentPage > 0) ShowPage(currentPage - 1);
        }

        private void ShowNextPage()
        {
            if (pages != null && currentPage < pages.Length - 1) ShowPage(currentPage + 1);
        }

        private void ShowPage(int index)
        {
            if (pages == null || index < 0 || index >= pages.Length) return;

            currentPage = index;
            for (var i = 0; i < pages.Length; i++)
                if (pages[i] != null)
                    pages[i].SetActive(i == currentPage);

            if (pageCounter != null) pageCounter.text = (currentPage + 1) + " / " + pages.Length;
            if (previousButton != null) previousButton.interactable = currentPage > 0;
            if (nextButton != null) nextButton.interactable = currentPage < pages.Length - 1;

            if (pageIndicators != null)
                for (var i = 0; i < pageIndicators.Length; i++)
                    if (pageIndicators[i] != null)
                        pageIndicators[i].color = i == currentPage ? activeIndicator : inactiveIndicator;

            if (currentPage == 4) ShowGalleryImage(0);
        }

        private void ShowGalleryImage(int index)
        {
            if (gallerySprites == null || galleryImage == null || index < 0 || index >= gallerySprites.Length)
                return;

            currentGalleryImage = index;
            galleryImage.sprite = gallerySprites[index];
            galleryImage.preserveAspect = true;
            if (galleryCaption != null && galleryCaptions != null && index < galleryCaptions.Length)
                galleryCaption.text = galleryCaptions[index];

            if (galleryButtons == null) return;
            for (var i = 0; i < galleryButtons.Length; i++)
            {
                var button = galleryButtons[i];
                if (button == null) continue;
                if (button.targetGraphic != null) button.targetGraphic.color = Color.white;

                var colors = button.colors;
                colors.normalColor = i == currentGalleryImage ? selectedGalleryColor : normalGalleryColor;
                colors.highlightedColor = Color.Lerp(colors.normalColor, Color.white, .22f);
                colors.selectedColor = colors.highlightedColor;
                colors.pressedColor = Color.Lerp(colors.normalColor, activeIndicator, .25f);
                colors.colorMultiplier = 1;
                button.colors = colors;
            }
        }

        private void CloseTutorial()
        {
            if (popupRoot != null) popupRoot.SetActive(false);
        }
    }
}
