namespace MushroomSurvival
{
    public enum SkillIconState
    {
        Ready,
        Using,
        Cooldown
    }

    /// <summary>Ready -> Using -> Cooldown -> Ready; Using returns straight to Ready while charges remain.</summary>
    internal sealed class SkillIconStateMachine
    {
        private abstract class State
        {
            public abstract SkillIconState Id { get; }
            public abstract void Enter(SkillIconView view);
            public virtual void Update(SkillIconView view, in SkillIconSnapshot snapshot) => view.ShowCharges(snapshot);
            public virtual void Exit(SkillIconView view) { }
        }

        private sealed class ReadyState : State
        {
            public override SkillIconState Id => SkillIconState.Ready;
            public override void Enter(SkillIconView view) => view.ShowIcon(view.Icons.Ready);
        }

        private sealed class UsingState : State
        {
            public override SkillIconState Id => SkillIconState.Using;
            public override void Enter(SkillIconView view) => view.ShowIcon(view.Icons.InUse);

            public override void Update(SkillIconView view, in SkillIconSnapshot snapshot)
            {
                if (snapshot.EffectRemaining > 0f)
                    view.ShowEffectGauge(snapshot.EffectRemaining);
                else
                    view.ShowCharges(snapshot);
            }
        }

        private sealed class CooldownState : State
        {
            public override SkillIconState Id => SkillIconState.Cooldown;

            public override void Enter(SkillIconView view)
            {
                view.ShowIcon(view.Icons.Cooldown);
                view.BeginFill(view.Icons.Ready);
            }

            public override void Update(SkillIconView view, in SkillIconSnapshot snapshot)
            {
                if (view.HasArt)
                    view.SetFill(snapshot.CooldownProgress);
                view.ShowCharges(snapshot);
            }

            public override void Exit(SkillIconView view) => view.EndFill();
        }

        private readonly State ready = new ReadyState();
        private readonly State inUse = new UsingState();
        private readonly State cooldown = new CooldownState();
        private readonly SkillIconView view;
        private State current;

        public SkillIconStateMachine(SkillIconView owner) => view = owner;

        public SkillIconState? Current => current?.Id;

        public void Tick(in SkillIconSnapshot snapshot)
        {
            var next = snapshot.InUse ? inUse : snapshot.ReadyCharges > 0 ? ready : cooldown;
            if (next != current)
            {
                current?.Exit(view);
                current = next;
                current.Enter(view);
            }
            current.Update(view, snapshot);
        }

        public void Stop()
        {
            current?.Exit(view);
            current = null;
        }
    }
}
