using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Owns the result scene UI. The podium itself is built by ResultSceneDirector.
    [DisallowMultipleComponent]
    public sealed class ResultSceneController : ActiveSceneController
    {
        [SerializeField] private GameObject canvas;
        [SerializeField] private Button leaveButton;

        public void Configure(GameObject resultCanvas, Button leave)
        {
            canvas = resultCanvas;
            leaveButton = leave;
        }

        private void Start()
        {
            var session = FindFirstObjectByType<SessionManager>();
            if (session == null)
            {
                Debug.LogWarning("ResultSceneController: SessionManager not found.");
                leaveButton.interactable = false;
                return;
            }

            ApplyKoreanFont(canvas);
            leaveButton.onClick.AddListener(() => RequestLeave(session));
        }
    }
}
