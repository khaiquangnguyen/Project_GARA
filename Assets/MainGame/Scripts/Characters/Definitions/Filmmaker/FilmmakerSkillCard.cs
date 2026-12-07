using System;
using GARA.SkillCards.QuickTime;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // A shot: one QTE per take; each hit plays that take's move and effects,
    // a miss plays nothing. See FilmmakerLiveSkillInputSession.
    [CreateAssetMenu(menuName = "GARA/Characters/Filmmaker/Shot Card", fileName = "ShotCard")]
    public class FilmmakerSkillCard : SkillCardDefinition
    {
        [Serializable]
        public class Take
        {
            [Tooltip("Null plays the card's animationSpec.")]
            public AttackAnimationSpec move;

            [SerializeReference]
            [SubclassPicker]
            public FilmmakerEffect[] effects = Array.Empty<FilmmakerEffect>();
        }

        private const string QteGroup = "QTE";

        public Take[] takes = Array.Empty<Take>();

        [BoxGroup(QteGroup)]
        public bool overrideQte;

        [BoxGroup(QteGroup)]
        [ShowIf(nameof(overrideQte))]
        public Qte qte = Qte.Default;

        protected override bool IsLive => true;

        protected override bool HasCardEffects => false;

        protected override bool HasPerfectEffects => false;

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            var filmmaker = host.Actor as Filmmaker;
            var qteConfig = overrideQte ? qte : filmmaker != null ? filmmaker.Qte : Qte.Default;
            var tiering = filmmaker != null ? filmmaker.SpecialTiering : SkillPerformanceTiering.Default;
            return new FilmmakerLiveSkillInputSession(host.GetDriver<QtePlayer>(), qteConfig, host.IsPlayerControlled, this, tiering);
        }

        private void OnValidate()
        {
            if (takes.Length == 0)
            {
                Debug.LogWarning($"{name}: a Filmmaker shot card needs at least one take.", this);
            }
        }
    }
}
