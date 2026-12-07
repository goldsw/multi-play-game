using System;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    [Serializable]
    public sealed class SkillVfxPrefabReference
    {
        public GameObject prefab;
        public Vector3 localOffset;
        public Vector3 localEulerAngles;
        [Min(0.01f), Tooltip("Multiplier applied to the prefab's authored root scale.")]
        public float scale = 1f;
    }

    [Serializable]
    public sealed class SkillEffectVfxEntry
    {
        [Min(0)] public int effectId;
        public SkillVfxPrefabReference impact;
        public SkillVfxPrefabReference duration;
        [Min(0.05f)] public float fadeOutSeconds = 0.8f;
    }

    [Serializable]
    public sealed class SkillObjectVfxEntry
    {
        public string skillId;
        public SkillVfxPrefabReference active;
        [Min(0.05f)] public float fadeOutSeconds = 0.8f;
    }

    [CreateAssetMenu(fileName = "SkillVfxCatalog", menuName = "Mushroom Survival/Client Skill VFX Catalog")]
    public sealed class ClientSkillVfxCatalog : ScriptableObject
    {
        public SkillVfxPrefabReference skillActivation;
        public SkillVfxPrefabReference itemPickup;
        public SkillVfxPrefabReference mushroomTransfer;
        public SkillVfxPrefabReference winnerCelebration;
        [Min(0.05f)] public float actionFadeOutSeconds = 0.35f;
        public SkillEffectVfxEntry[] effectEntries = Array.Empty<SkillEffectVfxEntry>();
        public SkillObjectVfxEntry[] objectEntries = Array.Empty<SkillObjectVfxEntry>();

        public SkillEffectVfxEntry FindEffect(int effectId)
        {
            if (effectEntries == null)
                return null;

            for (int index = 0; index < effectEntries.Length; index++)
                if (effectEntries[index] != null && effectEntries[index].effectId == effectId)
                    return effectEntries[index];

            return null;
        }

        public SkillObjectVfxEntry FindObject(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId) || objectEntries == null)
                return null;

            for (int index = 0; index < objectEntries.Length; index++)
            {
                var entry = objectEntries[index];
                if (entry != null && string.Equals(entry.skillId, skillId, StringComparison.Ordinal))
                    return entry;
            }

            return null;
        }
    }
}
