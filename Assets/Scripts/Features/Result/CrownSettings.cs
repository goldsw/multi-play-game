using UnityEngine;

namespace MushroomSurvival
{
    // How the winner's crown looks on a character. Art tunes the asset in Assets/Art/Props/Crown/Resources.
    [CreateAssetMenu(menuName = "Mushroom Survival/Result/Crown Settings")]
    public sealed class CrownSettings : ScriptableObject
    {
        [SerializeField, Tooltip("Crown model, one unit wide with its pivot at the middle of its base.")]
        private GameObject prefab;
        [SerializeField, Min(0.01f), Tooltip("Width of the crown in world units.")]
        private float width = 0.6f;
        [SerializeField, Tooltip("From the top of the head, in world units, turning with the character.")]
        private Vector3 offset = new(0f, 0.03f, 0f);
        [SerializeField, Tooltip("Tilt of the crown on the head.")]
        private Vector3 rotation = new(0f, 0f, -8f);

        public GameObject Prefab => prefab;
        public float Width => width;
        public Vector3 Offset => offset;
        public Vector3 Rotation => rotation;
    }
}
