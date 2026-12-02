using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Base of a scene shown on top of the persistent lobby. Once loaded it becomes the active scene on this
    // peer, so everything created while it is shown belongs to it and goes away with it.
    public abstract class ActiveSceneController : MonoBehaviour
    {
        private Font koreanFont;

        protected virtual void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        protected virtual void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        protected virtual void OnDestroy()
        {
            if (koreanFont != null)
                Destroy(koreanFont);
        }

        protected void ApplyKoreanFont(GameObject canvas)
        {
            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 22);
            if (koreanFont == null)
                return;
            foreach (var label in canvas.GetComponentsInChildren<Text>(includeInactive: true))
                label.font = koreanFont;
        }

        protected async void RequestLeave(SessionManager session)
        {
            try
            {
                await session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        // Scene objects are enabled before sceneLoaded is raised, and only a loaded scene can be activated.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene == gameObject.scene)
                SceneManager.SetActiveScene(scene);
        }
    }
}
