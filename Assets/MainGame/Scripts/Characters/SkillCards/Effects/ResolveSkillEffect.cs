namespace GARA.Characters
{
    // Plays a card-level SkillEffectDefinition as a step effect.
    public sealed class ResolveSkillEffect : ISkillEffect
    {
        private readonly SkillEffectDefinition _effect;

        public ResolveSkillEffect(SkillEffectDefinition effect)
        {
            _effect = effect;
        }

        public void ApplyEffect(in SkillEffectContext context)
        {
            _effect.Resolve(context);
        }
    }
}
