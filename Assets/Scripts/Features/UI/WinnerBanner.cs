using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Big WINNER image near the bottom with a pop-in animation. Owns its own Canvas in the InGame scene.
    // Without an image assigned it falls back to the old "우승!" text.
    [DisallowMultipleComponent]
    public sealed class WinnerBanner : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float popSeconds = 0.45f;
        [Tooltip("Optional override. Empty: the title_05 sprite from Resources/WinnerBannerArt is used.")]
        [SerializeField] private Sprite winnerImage;
        [Tooltip("Size of the image rectangle in the 1280x720 reference canvas; the image keeps its own proportions inside.")]
        [SerializeField] private Vector2 imageSize = new Vector2(640f, 320f);

        private GameObject overlay;
        private RectTransform labelRect;
        private Graphic graphic;
        private Text label;
        private Font koreanFont;
        private float shownAt;

        public bool IsVisible => overlay != null && overlay.activeSelf;

        public void Show(string text)
        {
            if (overlay == null)
                CreateOverlay();
            if (label != null)
                label.text = text;
            shownAt = Time.unscaledTime;
            Apply(0f);
            overlay.SetActive(true);
        }

        public void Hide()
        {
            if (overlay != null)
                overlay.SetActive(false);
        }

        private void Update()
        {
            if (IsVisible)
                Apply((Time.unscaledTime - shownAt) / popSeconds);
        }

        // Overshoot scale-in (ease-out-back) with a quick fade.
        private void Apply(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float eased = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            labelRect.localScale = Vector3.one * Mathf.Max(0.01f, eased);
            var color = graphic.color;
            color.a = Mathf.Clamp01(t * 3f);
            graphic.color = color;
        }

        private void CreateOverlay()
        {
            overlay = new GameObject("Winner Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(transform, false);
            overlay.SetActive(false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            var banner = new GameObject("Winner", typeof(RectTransform));
            labelRect = banner.GetComponent<RectTransform>();
            labelRect.SetParent(overlay.transform, false);
            // Anchored to the bottom so the winner (screen center) stays visible and it clears the corner HUD at any resolution.
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = new Vector2(0f, 150f);

            if (winnerImage == null)
            {
                var art = Resources.Load<WinnerBannerArt>(WinnerBannerArt.ResourceName);
                winnerImage = art != null ? art.image : null;
            }
            if (winnerImage != null)
            {
                var image = banner.AddComponent<Image>();
                image.sprite = winnerImage;
                image.preserveAspect = true;
                image.raycastTarget = false;
                labelRect.sizeDelta = imageSize;
                graphic = image;
                return;
            }

            labelRect.sizeDelta = new Vector2(900f, 170f);
            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 120);
            label = banner.AddComponent<Text>();
            label.font = koreanFont != null ? koreanFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 120;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = new Color(1f, 0.86f, 0.2f, 1f);
            label.raycastTarget = false;
            var outline = banner.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.1f, 0f, 0.9f);
            outline.effectDistance = new Vector2(6f, -6f);
            graphic = label;
        }

        private void OnDestroy()
        {
            if (overlay != null)
                Destroy(overlay);
            if (koreanFont != null)
                Destroy(koreanFont);
        }
    }
}
