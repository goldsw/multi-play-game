using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>Shows the mushroom model above a player while its synchronized role is tagger.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkillCaster))]
    public sealed class MushroomTaggerVisual : NetworkBehaviour
    {
        [SerializeField] private GameObject mushroomPrefab;
        [SerializeField] private Vector3 localPosition = new(0.45f, 0.9f, 0f);
        [SerializeField] private Vector3 localEulerAngles = new(0f, 0f, -15f);
        [SerializeField] private Vector3 localScale = new(0.25f, 0.25f, 0.25f);

        private SkillCaster caster;
        private GameObject mushroomInstance;

        private void Awake()
        {
            caster = GetComponent<SkillCaster>();
            if (mushroomPrefab == null)
                mushroomPrefab = Resources.Load<GameObject>("Models/Maps/Mushroom");
        }

        private void LateUpdate()
        {
            if (caster == null || !caster.IsSpawned)
                return;

            if (caster.IsTagger && mushroomInstance == null && mushroomPrefab != null)
            {
                mushroomInstance = Instantiate(mushroomPrefab, transform);
                mushroomInstance.transform.localPosition = localPosition;
                mushroomInstance.transform.localRotation = Quaternion.Euler(localEulerAngles);
                mushroomInstance.transform.localScale = localScale;
            }

            if (mushroomInstance != null && mushroomInstance.activeSelf != caster.IsTagger)
                mushroomInstance.SetActive(caster.IsTagger);
        }
    }
}
