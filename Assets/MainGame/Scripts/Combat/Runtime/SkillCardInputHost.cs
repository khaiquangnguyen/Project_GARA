using System;
using GARA.Characters;
using GARA.Input;
using GARA.SkillCards.QuickTime;
using UnityEngine;

namespace GARA.Combat
{
    // Combat-side implementation of ISkillInputHost — gives a skill card's
    // input session access to whatever driver component its concrete
    // minigame needs (a rhythm conductor, a QTE player, etc.) plus a
    // MonoBehaviour to run coroutines on, without GARA.Characters needing to
    // know anything about GARA.Combat. Also raises the two UI-facing
    // announcements around an input phase (static events, invoked from an
    // instance method).
    public class SkillCardInputHost : MonoBehaviour, ISkillInputHost
    {
        [SerializeField] private Component[] drivers;

        public static event Action<SkillCardDefinition> InputPhaseStarted;
        public static event Action<SkillPerformance> InputPhaseEnded;

        public MonoBehaviour CoroutineRunner => this;
        public CharacterDefinition Actor { get; set; }
        public bool IsPlayerControlled { get; set; } = true;
        public int XAp { get; set; }
        public PassiveRuntimeSet Passives { get; set; }
        public SkillCardMastery CardMastery { get; set; }
        public Func<bool> PerformingCheck { get; set; }
        public bool IsPerforming => PerformingCheck != null && PerformingCheck();

        public T GetDriver<T>() where T : Component
        {
            foreach (var driver in drivers)
            {
                if (driver is T match)
                {
                    return match;
                }
            }

            return null;
        }

        [Tooltip("The QTE a copy played by QTE (the Mimic's) runs, one per step.")]
        [SerializeField] private Qte copyQte = Qte.Default;

        public ISkillInputSession CreateQteStepsSession(QteSteps steps)
        {
            return new QteStepsLiveSkillInputSession(GetDriver<QtePlayer>(), copyQte, IsPlayerControlled, steps);
        }

        // Sets every driver that can play itself (Character Test window).
        public void SetAutoPlay(AutoPlayMode mode)
        {
            foreach (var driver in drivers)
            {
                if (driver is IAutoPlayable autoPlayable)
                {
                    autoPlayable.AutoPlay = mode;
                }
            }
        }

        public void RaiseInputPhaseStarted(SkillCardDefinition card)
        {
            InputPhaseStarted?.Invoke(card);
        }

        public void RaiseInputPhaseEnded(SkillPerformance performance)
        {
            InputPhaseEnded?.Invoke(performance);
        }
    }
}
