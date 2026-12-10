using GARA.SkillCards.InputSets;
using GARA.SkillCards.QuickTime;
using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Holds what every Filmmaker card shares.
    public class Filmmaker : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.Qte;

        [Header("Specials (shared by every Filmmaker card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [Tooltip("The timing prompt every shot card plays, one per take.")]
        [SerializeField]
        private Qte qte = Qte.Default;

        public SkillPerformanceTiering SpecialTiering => specialTiering;

        public Qte Qte => qte;

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                // Instant cards (no minigame, e.g. Cut!!!!) are fine; another
                // class's minigame card is not.
                if (card is LiveInputSetSkillCard)
                {
                    Debug.LogWarning($"{name}: Filmmaker minigame cards must be FilmmakerSkillCard (QTE). '{card.name}' is not.", this);
                }
            }
        }
    }
}
