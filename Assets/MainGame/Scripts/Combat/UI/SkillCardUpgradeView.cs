using GARA.Characters;
using TMPro;
using UnityEngine;

namespace GARA.Combat
{
    // Prompts a level-up pick (see CombatSceneManager.SkillCardUpgrade): the
    // highlighted card, the level it would reach and what that adds.
    public class SkillCardUpgradeView : MonoBehaviour
    {
        [Tooltip("Shown only during a pick. A child, not this object, so it keeps listening.")]
        [SerializeField] private GameObject root;

        [SerializeField] private TMP_Text label;

        private void Awake()
        {
            SetVisible(false);
        }

        private void OnEnable()
        {
            CombatSceneManager.SkillCardUpgradeChoiceChanged += OnChoiceChanged;
            CombatSceneManager.SkillCardUpgradeEnded += OnEnded;
        }

        private void OnDisable()
        {
            CombatSceneManager.SkillCardUpgradeChoiceChanged -= OnChoiceChanged;
            CombatSceneManager.SkillCardUpgradeEnded -= OnEnded;
        }

        private void OnChoiceChanged(SkillCardDefinition card, int level, int pendingPicks)
        {
            if (label != null)
            {
                var name = string.IsNullOrEmpty(card.displayName) ? card.name : card.displayName;
                var picks = pendingPicks > 1 ? $" ({pendingPicks} picks)" : string.Empty;
                label.text = $"Level up{picks}: {name} Lv{level} > Lv{level + 1}\n"
                             + $"{card.LevelDescription(level + 1)}\n"
                             + "A/D choose · Enter level up · Esc later";
            }

            SetVisible(true);
        }

        private void OnEnded()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }
    }
}
