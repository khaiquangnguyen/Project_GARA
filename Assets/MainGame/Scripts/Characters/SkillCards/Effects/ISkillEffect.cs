namespace GARA.Characters
{
    // An effect a live skill step applies on its hit. Implemented in code
    // per effect; authored data is only what each implementation exposes.
    public interface ISkillEffect
    {
        // Touches only the user, so targets off stage stay there for it.
        bool AffectsOnlyUser => false;

        void ApplyEffect(in SkillEffectContext context);
    }
}
