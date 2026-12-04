using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// The skill button art and the gauge ring around it. A skill with a three-art set covers the whole button and
    /// recharges by revealing the ready art over the dark one; a skill without it keeps the small icon and the ring.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillIconView : MonoBehaviour
    {
        private const float ArtRingScale = 1.16f; // puts the ring just outside the white rim of the art
        private const float PlainIconScale = 0.58f;

        private Image disc;
        private Image ringTrack;
        private Image ringFill;
        private Image icon;
        private Image iconFill;
        private CooldownTimer gauge;
        private Color discColor;
        private SkillDefinition skill;
        private SkillIconStateMachine machine;

        public SkillIconState? State => machine?.Current;
        public Sprite ShownSprite => icon.sprite;
        public Sprite FillSprite => iconFill.enabled ? iconFill.sprite : null;
        public float FillAmount => iconFill.enabled ? iconFill.fillAmount : 0f;
        public bool RingVisible => ringFill.enabled;
        public float RingAmount => ringFill.fillAmount;

        internal bool HasArt => skill != null && skill.Icons.IsComplete;

        internal SkillIconSet Icons => skill.Icons;

        internal void Configure(Image background, Image track, Image fill, Image baseIcon, Image overlay,
            CooldownTimer timer)
        {
            disc = background;
            ringTrack = track;
            ringFill = fill;
            icon = baseIcon;
            iconFill = overlay;
            gauge = timer;
            discColor = disc.color;
            SetUpSweep(icon, false);
            SetUpSweep(iconFill, true);
            iconFill.type = Image.Type.Filled;
            iconFill.enabled = false;
        }

        public void Bind(SkillDefinition definition)
        {
            machine?.Stop();
            skill = definition;
            machine = definition != null ? new SkillIconStateMachine(this) : null;

            // The transparent disc still receives the press.
            disc.color = HasArt ? Color.clear : discColor;
            float iconScale = HasArt ? 1f : PlainIconScale;
            Resize(icon, iconScale);
            Resize(iconFill, iconScale);
            Resize(ringTrack, HasArt ? ArtRingScale : 1f);
            Resize(ringFill, HasArt ? ArtRingScale : 1f);
            SetRing(!HasArt);
        }

        public void Render(SkillCaster caster, double now)
        {
            if (skill != null)
                machine.Tick(SkillIconSnapshot.From(caster, skill, now));
        }

        internal void ShowIcon(Sprite art)
        {
            icon.sprite = HasArt ? art : skill.SkillIcon;
            icon.enabled = icon.sprite != null;
        }

        internal void BeginFill(Sprite art)
        {
            if (!HasArt)
                return;

            iconFill.sprite = art;
            iconFill.enabled = true;
            icon.type = Image.Type.Filled;
            SetFill(0f);
        }

        // The art is translucent inside, so the base only keeps the part the fill has not reached yet.
        internal void SetFill(float progress)
        {
            iconFill.fillAmount = Mathf.Clamp01(progress);
            icon.fillAmount = 1f - iconFill.fillAmount;
        }

        internal void EndFill()
        {
            iconFill.enabled = false;
            icon.type = Image.Type.Simple;
        }

        /// <summary>Ready charges out of all of them. A single-charge skill with art needs no ring.</summary>
        internal void ShowCharges(in SkillIconSnapshot snapshot)
        {
            SetRing(!HasArt || snapshot.Capacity > 1);
            if (snapshot.Capacity > 1)
                gauge.SetChargeGauge(snapshot.ReadyCharges, snapshot.Capacity);
            else
                gauge.SetSkillGauge(snapshot.CooldownProgress, false);
        }

        internal void ShowEffectGauge(float remaining)
        {
            SetRing(true);
            gauge.SetSkillGauge(remaining, true);
        }

        private static void SetUpSweep(Image image, bool clockwise)
        {
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = clockwise;
        }

        private void SetRing(bool visible) => ringTrack.enabled = ringFill.enabled = visible;

        private static void Resize(Image image, float scale)
        {
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.one * ((1f - scale) * 0.5f);
            rect.anchorMax = Vector2.one - rect.anchorMin;
        }
    }
}
