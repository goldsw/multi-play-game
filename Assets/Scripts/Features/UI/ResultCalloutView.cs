using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // One rank label of the result screen: a bent leader line from a character to "name #rank" and the reward.
    // The view sits on the point of the character the line starts from and lays everything out around it.
    [DisallowMultipleComponent]
    public sealed class ResultCalloutView : MonoBehaviour
    {
        private const float LineThickness = 3f;
        private const float TextGap = 8f;
        // Shares of the entrance animation: slanted segment, level segment, then the text.
        private const float SlantEnd = 0.35f;
        private const float RunEnd = 0.6f;

        [SerializeField, Tooltip("Start of the line inside the character's screen rectangle (0,0 = bottom left).")]
        private Vector2 anchorInCharacter = new(0.5f, 0.5f);
        [SerializeField, Tooltip("From the start of the line to its bend, in canvas units.")]
        private Vector2 elbowOffset = new(60f, 60f);
        [SerializeField, Tooltip("Length of the level segment. Negative runs to the left and right-aligns the text.")]
        private float runLength = 50f;
        [SerializeField] private RectTransform dot;
        [SerializeField] private RectTransform slant;
        [SerializeField] private RectTransform run;
        [SerializeField] private CanvasGroup textGroup;
        [SerializeField] private Text title;
        [SerializeField] private Text reward;

        private Transform character;

        public bool IsShown => gameObject.activeInHierarchy && character != null && textGroup.alpha >= 1f;
        public string Title => title.text;
        public string Reward => reward.text;
        public Vector2 ElbowOffset => elbowOffset;
        public float RunLength => runLength;
        public RectTransform TitleRect => title.rectTransform;
        public RectTransform RewardRect => reward.rectTransform;

        public void Configure(Vector2 anchor, Vector2 elbow, float length, RectTransform dotRect, RectTransform slantRect,
            RectTransform runRect, CanvasGroup group, Text titleText, Text rewardText)
        {
            anchorInCharacter = anchor;
            elbowOffset = elbow;
            runLength = length;
            dot = dotRect;
            slant = slantRect;
            run = runRect;
            textGroup = group;
            title = titleText;
            reward = rewardText;
        }

        public void Show(Transform target, string titleValue, string rewardValue)
        {
            character = target;
            title.text = titleValue;
            reward.text = rewardValue;
            LayoutText();
            SetProgress(0f);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            character = null;
            gameObject.SetActive(false);
        }

        public void SetProgress(float progress)
        {
            var end = elbowOffset + new Vector2(runLength, 0f);
            Stretch(slant, Vector2.zero, elbowOffset, Mathf.InverseLerp(0f, SlantEnd, progress));
            Stretch(run, elbowOffset, end, Mathf.InverseLerp(SlantEnd, RunEnd, progress));
            textGroup.alpha = Mathf.InverseLerp(RunEnd, 1f, progress);
            dot.anchoredPosition = Vector2.zero;
        }

        // False once the character is gone, such as when the result was cleared.
        public bool Follow(Camera view, RectTransform canvas)
        {
            if (character == null)
                return false;

            var screen = ScreenRect(view, character);
            var point = screen.min + Vector2.Scale(screen.size, anchorInCharacter);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, point, null, out var local))
                transform.localPosition = local;
            return true;
        }

        private void LayoutText()
        {
            bool leftward = runLength < 0f;
            var end = elbowOffset + new Vector2(runLength + (leftward ? -TextGap : TextGap), 0f);
            Place(title, end, leftward);
            Place(reward, end + new Vector2(0f, -title.rectTransform.sizeDelta.y * 0.5f - reward.rectTransform.sizeDelta.y * 0.5f),
                leftward);
        }

        private static void Place(Text text, Vector2 position, bool leftward)
        {
            var rect = text.rectTransform;
            rect.pivot = new Vector2(leftward ? 1f : 0f, 0.5f);
            rect.anchoredPosition = position;
            text.alignment = leftward ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }

        private static void Stretch(RectTransform line, Vector2 from, Vector2 to, float fraction)
        {
            var delta = to - from;
            line.pivot = new Vector2(0f, 0.5f);
            line.anchoredPosition = from;
            line.sizeDelta = new Vector2(delta.magnitude * fraction, LineThickness);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private static Rect ScreenRect(Camera view, Transform target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(target.position + Vector3.up * 0.5f, Vector3.one);
            for (int index = 0; index < renderers.Length; index++)
            {
                if (index == 0)
                    bounds = renderers[index].bounds;
                else
                    bounds.Encapsulate(renderers[index].bounds);
            }

            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector2 point = view.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
