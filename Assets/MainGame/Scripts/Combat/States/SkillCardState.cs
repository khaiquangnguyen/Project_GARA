using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using GARA.Characters.Bard;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Combat
{
    // A skill card's state on its character: plays the card's own
    // animationSpec (a live card's perfect finale, and the range it dashes in
    // to) unless the executor overrides it for one play (a live bar's move).
    // Deals no damage itself — the card's effects resolve through
    // CharacterStateContext.OnImpact on the clip's "hit" event.
    //
    // Safety net: if the hit event never fires (missing on the clip, or the
    // state is cut short, e.g. by the next live bar), OnImpact is still
    // invoked once, so a card's effects are never silently dropped.
    public abstract class SkillCardState : AttackSpecAnimationState
    {
        [Tooltip("The skill card that plays this state. The character's card pool is built from these.")]
        [Expandable]
        [SerializeField]
        private SkillCardDefinition skillCard;

        public override SkillCardDefinition SkillCard => skillCard;

        // Live cards: staging that runs once the performer is in position,
        // before the input set shows (e.g. the Chef putting the foe in the
        // pot). The session begins when the routine ends; null to begin at
        // once. strike lands the card's StagingEffects on a target.
        public virtual IEnumerator BeforeLiveSession(AttackExecutor executor, IReadOnlyList<ICombatTarget> targets, System.Action<ICombatTarget> strike)
        {
            return null;
        }

        // Live cards: undoes BeforeLiveSession's staging once the card is
        // done. Also called if the session never began.
        public virtual void AfterLiveSkillCard()
        {
        }

        protected override AttackAnimationSpec DefaultSpec => skillCard != null ? skillCard.animationSpec : null;

        private CharacterStateContext _context;
        private bool _impactInvoked;
        private bool _impactOnEveryHit;
        private AttackAnimationSpec _playingSpec;
        private bool _cheerPending;

        // Impact on the first frame, for a move with Impact At Start.
        private bool _impactPending;

        // Clip time at which the parry window opens; -1 when none.
        private float _parryLeadTime = -1f;

        // Clip time of the first hit; -1 when the clip has none.
        private float _hitTime = -1f;

        public override void Enter(CharacterStateContext context)
        {
            // Read before base.Enter consumes the one-play override.
            _impactOnEveryHit = (skillCard != null && skillCard.ImpactOnEveryHit)
                                || (NextSpec != null && NextSpec.ImpactOnEveryHit);
            var impactAtStart = NextSpec != null ? NextSpec.ImpactAtStart : DefaultSpec != null && DefaultSpec.ImpactAtStart;
            _playingSpec = NextSpec;
            _cheerPending = _playingSpec is FinaleAttackAnimationSpec;
            base.Enter(context);
            _playingSpec?.SwingSound.Play();
            _context = context;
            _impactInvoked = false;
            _impactPending = impactAtStart;

            // The parry window opens its lead of game time before the first
            // hit, or at the clip's start when the hit comes sooner.
            _parryLeadTime = -1f;
            _hitTime = TryGetEventClipTime(ActiveClipName, HitEventName, out var hitTime) ? hitTime : -1f;
            if (context.ParryWindow != null && _hitTime >= 0f)
            {
                _parryLeadTime = Mathf.Max(0f, _hitTime - context.ParryWindow.LeadSeconds * ActivePlaybackSpeed);
            }
        }

        private void Update()
        {
            if (_impactPending)
            {
                _impactPending = false;
                InvokeImpactIfNeeded();
            }

            if (_parryLeadTime < 0f || ActiveAnimationTime < _parryLeadTime)
            {
                return;
            }

            _parryLeadTime = -1f;
            OpenParryWindow();
        }

        // Game-time seconds left until the first hit (-1 once past it or
        // when the clip has none).
        private void OpenParryWindow()
        {
            var clipSecondsLeft = _hitTime - ActiveAnimationTime;
            _context.ParryWindow?.Open(_hitTime >= 0f && clipSecondsLeft > 0f ? clipSecondsLeft / ActivePlaybackSpeed : -1f);
        }

        protected override void OnSpineEvent(string eventName)
        {
            if (!IsHitEvent(eventName))
            {
                return;
            }

            if (_impactOnEveryHit)
            {
                _impactInvoked = true;
                PlayHitSound();
                _context.OnImpact?.Invoke();
                return;
            }

            InvokeImpactIfNeeded();
        }

        protected override void OnBeforeFinished()
        {
            InvokeImpactIfNeeded();
        }

        // Cut short (e.g. by the next live bar) before its hit event — still
        // deliver the impact.
        public override void Exit()
        {
            _parryLeadTime = -1f;
            _impactPending = false;
            InvokeImpactIfNeeded();
            base.Exit();
        }

        private void InvokeImpactIfNeeded()
        {
            if (_impactInvoked)
            {
                return;
            }

            _impactInvoked = true;
            PlayHitSound();
            _context.OnImpact?.Invoke();
        }

        // A projectile's hit sound plays when it lands (ProjectileFlight).
        // The Bard's mood picks its own hit sound (MoodSwingPassive).
        private void PlayHitSound()
        {
            if (_cheerPending)
            {
                _cheerPending = false;
                ((FinaleAttackAnimationSpec)_playingSpec).CheerSound.Play();
            }

            if (_playingSpec != null && _playingSpec.Projectile == null)
            {
                (MoodSwingPassive.HitSoundOf(_context.Self) ?? _playingSpec.HitSound).Play();
            }
        }
    }
}
