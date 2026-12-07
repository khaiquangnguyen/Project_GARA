namespace GARA.Characters
{
    // The host a skill card's input session runs against — gives it access
    // to whatever driver component the concrete minigame needs (a rhythm
    // conductor, a shake detector, etc.) plus a MonoBehaviour to run
    // coroutines on, without the session needing to know what implements
    // this (e.g. AttackExecutor on the Combat side).
    public interface ISkillInputHost
    {
        T GetDriver<T>() where T : UnityEngine.Component;

        UnityEngine.MonoBehaviour CoroutineRunner { get; }

        // The character using the card.
        CharacterDefinition Actor { get; }

        // The actor's live passives; null outside a battle.
        PassiveRuntimeSet Passives { get; }

        // The actor's card levels; null outside a battle.
        SkillCardMastery CardMastery { get; }

        // True while the card's moves are playing out (a swing, a projectile
        // in flight), e.g. to hold a decision timer.
        bool IsPerforming { get; }

        // False when the AI plays the card, so the session decides itself.
        bool IsPlayerControlled { get; }

        // AP spent on a costs-X card (see SkillCardDefinition.costsX); 0 when
        // the card isn't one, or was played without paying (debug, AI).
        int XAp { get; }

        // A session running one QTE per step of steps (see QteSteps).
        ISkillInputSession CreateQteStepsSession(QteSteps steps);
    }
}
