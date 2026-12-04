using System;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>The three button arts of one skill. A skill without a complete set keeps its single icon.</summary>
    [Serializable]
    public struct SkillIconSet
    {
        [SerializeField] private Sprite ready;
        [SerializeField] private Sprite inUse;
        [SerializeField] private Sprite cooldown;

        public Sprite Ready => ready;
        public Sprite InUse => inUse;
        public Sprite Cooldown => cooldown;
        public bool IsComplete => ready != null && inUse != null && cooldown != null;
    }
}
