using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // Reveals one callout per ranked character, one after another, and keeps them on the characters.
    [DisallowMultipleComponent]
    public sealed class ResultRankLabels : MonoBehaviour
    {
        [SerializeField, Tooltip("Index 0 = 1st place.")] private ResultCalloutView[] callouts;
        [SerializeField, Min(0f), Tooltip("Delay between two labels; the last place appears first.")]
        private float stagger = 0.3f;
        [SerializeField, Min(0.01f)] private float revealDuration = 0.4f;

        private readonly List<(ResultCalloutView View, float Delay)> shown = new();
        private Camera view;
        private float elapsed;

        public IReadOnlyList<ResultCalloutView> Callouts => callouts;
        public bool IsRevealed =>
            shown.Count > 0 && elapsed >= shown[shown.Count - 1].Delay + revealDuration;

        public void Configure(ResultCalloutView[] views) => callouts = views;

        public void Show(Camera camera, IReadOnlyList<(int Rank, Transform Character, string Title, string Reward)> rows)
        {
            Hide();
            view = camera;
            elapsed = 0f;
            for (int rank = callouts.Length; rank >= 1; rank--)
            {
                foreach (var row in rows)
                {
                    if (row.Rank != rank)
                        continue;
                    var callout = callouts[rank - 1];
                    callout.Show(row.Character, row.Title, row.Reward);
                    shown.Add((callout, shown.Count * stagger));
                    break;
                }
            }
            LateUpdate();
        }

        public void Hide()
        {
            shown.Clear();
            if (callouts == null)
                return;
            foreach (var callout in callouts)
                if (callout != null)
                    callout.Hide();
        }

        // After the camera and the animations have moved the characters for this frame.
        private void LateUpdate()
        {
            if (view == null || shown.Count == 0)
                return;

            elapsed += Time.unscaledDeltaTime;
            var canvas = (RectTransform)transform;
            foreach (var (callout, delay) in shown)
            {
                if (!callout.Follow(view, canvas))
                {
                    callout.Hide();
                    continue;
                }
                callout.SetProgress(Mathf.Clamp01((elapsed - delay) / revealDuration));
            }
        }
    }
}
