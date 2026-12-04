using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class InGameCooldownHud : MonoBehaviour
    {
        private NetworkManager network;
        private SessionNetworkState sessionState;
        private GameObject canvas;
        private SkillCaster caster;
        private NetworkObject boundPlayer;
        private SkillDefinition boundSkill;
        private CharacterStateMachine character;
        private ItemSlotView itemView;

        public CooldownSlot SkillSlot { get; private set; }
        public CooldownSlot ItemSlot { get; private set; }
        public SkillIconView SkillIcon { get; private set; }

        public void Configure(NetworkManager manager, SessionNetworkState state)
        {
            network = manager;
            sessionState = state;
            canvas = CooldownHudLayout.Create(transform, RequestSkill, RequestItem, out var skill, out var item,
                out var skillIcon, out itemView);
            SkillSlot = skill;
            SkillIcon = skillIcon;
            ItemSlot = item;
            canvas.SetActive(false);
        }

        private void Update()
        {
            var player = network.LocalClient?.PlayerObject;
            if (sessionState.Status != SessionStatus.Playing || player == null || !player.IsSpawned)
            {
                if (canvas.activeSelf)
                {
                    SkillSlot.Unequip();
                    SkillIcon.Bind(null);
                    ItemSlot.Unequip();
                    itemView.Bind(null);
                    caster = null;
                    boundPlayer = null;
                    boundSkill = null;
                    character = null;
                    canvas.SetActive(false);
                }
                return;
            }

            if (boundPlayer != player)
            {
                boundPlayer = player;
                caster = player.GetComponent<SkillCaster>();
                character = player.GetComponent<CharacterStateMachine>();
                itemView.Bind(player.GetComponent<PlayerItemInventory>());
                canvas.SetActive(true);
            }
            SkillSlot.SetLocked(character?.AllowsPlayerActions == false);
            ItemSlot.SetLocked(character?.AllowsItemUse == false);
            var currentSkill = caster?.Skill;
            if (currentSkill != boundSkill)
            {
                boundSkill = currentSkill;
                SkillSlot.Init(currentSkill?.SkillIcon);
                SkillIcon.Bind(currentSkill);
            }

            double now = network.ServerTime.Time;
            if (currentSkill != null)
                SkillIcon.Render(caster, now);

            ItemSlot.Timer.Render(now);
            itemView.Render();
        }

        private void RequestSkill()
        {
            if (boundSkill != null && !SkillSlot.IsLocked)
                caster.RequestCast();
        }

        private void RequestItem()
        {
            if (!ItemSlot.IsLocked)
                itemView.RequestUse();
        }
    }
}
