using System;

namespace GARA.Characters.Filmmaker
{
    // An effect on a Filmmaker take's hit; applies whenever the take's QTE
    // is hit.
    [Serializable]
    public abstract class FilmmakerEffect : ISkillEffect
    {
        public abstract void ApplyEffect(in SkillEffectContext context);
    }
}
