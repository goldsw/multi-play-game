using System;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    // 스킨 사운드 묶음에서 찾을 수 있는 소리의 종류입니다. 새 소리는 여기에 항목을 추가합니다.
    public enum SkinSoundEvent { SkillUse }

    /// <summary>
    /// 스킨 하나가 쓰는 사운드 묶음입니다. 비어 있는 칸은 "소리 없음"이며 재생하는 쪽은 조용히 넘어갑니다.
    /// </summary>
    [CreateAssetMenu(fileName = "SkinSoundSet", menuName = "Mushroom Survival/Skin Sound Set")]
    public sealed class SkinSoundSet : ScriptableObject
    {
        [Tooltip("스킬을 사용할 때 재생할 소리입니다. 비워두면 소리가 나지 않습니다.")]
        public AudioClip skillUse;

        // 소리 종류에 맞는 클립을 반환합니다. 없으면 null입니다.
        public AudioClip GetClip(SkinSoundEvent soundEvent)
        {
            switch (soundEvent)
            {
                case SkinSoundEvent.SkillUse: return skillUse;
                default: return null;
            }
        }

        // 세트가 없거나 클립이 비어 있어도 예외 없이 false를 반환합니다.
        public static bool TryGetClip(SkinSoundSet set, SkinSoundEvent soundEvent, out AudioClip clip)
        {
            clip = set != null ? set.GetClip(soundEvent) : null;
            return clip != null;
        }
    }
}
