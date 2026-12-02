using UnityEngine;

namespace MushroomSurvival
{
    // Opens the result scene looking down at the floor and eases the camera into its authored pose, which
    // faces the podium. Local presentation only.
    [DisallowMultipleComponent]
    public sealed class ResultCameraIntro : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float duration = 2.5f;
        [SerializeField, Tooltip("Progress over normalized time.")]
        private AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Tooltip("Where the camera starts.")]
        private Vector3 startPosition = new(0f, 5.5f, -7f);
        [SerializeField, Tooltip("Point on the floor the camera looks at when it starts.")]
        private Vector3 startLookPoint = new(0f, 0f, -5.5f);

        private Vector3 endPosition;
        private Quaternion endRotation;
        private float elapsed;
        private bool playing;

        public float Duration => duration;
        public float Progress => Mathf.Clamp01(elapsed / duration);
        public bool IsPlaying => playing;
        public bool IsComplete { get; private set; }

        // Waits at the start pose, so the podium is never shown before the move begins.
        private void Awake()
        {
            endPosition = transform.position;
            endRotation = transform.rotation;
            Apply(0f);
        }

        public void Play()
        {
            if (playing || IsComplete)
                return;
            elapsed = 0f;
            playing = true;
        }

        private void Update()
        {
            if (!playing)
                return;

            // The cap keeps a loading hitch from skipping most of the move.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Apply(Progress);
            if (Progress < 1f)
                return;

            playing = false;
            IsComplete = true;
        }

        private void Apply(float time)
        {
            float t = time >= 1f ? 1f : curve.Evaluate(time);
            var startRotation = Quaternion.LookRotation(startLookPoint - startPosition, Vector3.up);
            transform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, endPosition, t),
                Quaternion.Slerp(startRotation, endRotation, t));
        }
    }
}
