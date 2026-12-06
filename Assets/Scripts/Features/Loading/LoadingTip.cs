using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival.Loading
{
    /// <summary>
    /// The phrase after "TIP:" on the loading screen. Every time the screen comes up it takes one phrase at random
    /// (never the same twice in a row). Add or edit the phrases in the inspector of the LoadingScreen prefab
    /// (Assets/Resources/LoadingScreen.prefab).
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class LoadingTip : MonoBehaviour
    {
        [SerializeField, TextArea(1, 3)] private string[] tips =
        {
            "야미는 돼지고양이다",
            "항상 두통에 시달리고 있다. 이 두통이 심해지면 이상한 힘을 쓰기 시작한다",
            "토끼는 한때 피자가게에서 인형탈 알바를 했었습니다"
        };

        private Text label;
        private Font koreanFont;
        private int lastIndex = -1;

        public string Current => label != null ? label.text : "";

        private void Awake()
        {
            label = GetComponent<Text>();
            // The built-in font has no Hangul; the OS font does.
            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, label.fontSize);
            if (koreanFont != null)
                label.font = koreanFont;
        }

        private void OnDestroy()
        {
            if (koreanFont != null)
                Destroy(koreanFont);
        }

        /// <summary>Takes a new random phrase. An empty list leaves the line blank.</summary>
        public void Roll()
        {
            if (label == null)
                label = GetComponent<Text>();
            if (tips == null || tips.Length == 0)
            {
                label.text = "";
                return;
            }

            int index = Random.Range(0, tips.Length);
            if (tips.Length > 1 && index == lastIndex)
                index = (index + 1 + Random.Range(0, tips.Length - 1)) % tips.Length;
            lastIndex = index;
            label.text = tips[index];
        }
    }
}
