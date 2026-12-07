using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // What one level of a Chef special adds; levels stack, so a level-3
    // special runs its level-2 and level-3 effects too.
    [Serializable]
    public class ChefSpecialLevel
    {
        [TextArea]
        public string description;

        [Tooltip("Added to the card's finale effects, each gated on the whole run as usual.")]
        [SerializeReference]
        [SubclassPicker]
        public InputSetStepEffect[] finaleEffects = Array.Empty<InputSetStepEffect>();
    }
}
