using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Combat
{
    // Hovering a character shows its passive in the card info popup, beside
    // the character. A card's popup takes priority. It shows only while the
    // player is free to pick a card (see CanAct): never during targeting, a
    // card's input or resolution, enemy turns, parries or offers.
    public partial class CombatSceneManager
    {
        [Header("Passive Popup")]
        [Tooltip("Optional. The card info popup, reused for a hovered character's passive.")]
        [SerializeField] private SkillCardInfoPopup passivePopup;

        private CombatParticipant _hoveredCharacter;

        private void RefreshPassivePopup()
        {
            if (passivePopup == null || _battle == null)
            {
                return;
            }

            var hovered = CanAct() ? CharacterUnderPointer() : null;
            if (hovered != _hoveredCharacter)
            {
                passivePopup.Hide(_hoveredCharacter);
                _hoveredCharacter = hovered;
            }

            // Already showing it, or showing a card.
            if (hovered == null || passivePopup.Owner != null)
            {
                return;
            }

            var passives = hovered.definition.Passives.Where(passive => passive != null).ToList();
            if (passives.Count == 0)
            {
                return;
            }

            var title = string.Join(" / ", passives.Select(passive => passive.displayName));
            var description = string.Join("\n\n", passives.Select(passive => passive.description));
            passivePopup.Show(hovered, title, description, hovered.SceneTransform, IdleBodyOf(hovered));
        }

        // The living character whose idle body is under the pointer.
        private CombatParticipant CharacterUnderPointer()
        {
            var mouse = Mouse.current;
            var camera = Camera.main;
            if (mouse == null || camera == null)
            {
                return null;
            }

            Vector2 point = camera.ScreenToWorldPoint(mouse.position.ReadValue());
            foreach (var participant in _battle.AllParticipants)
            {
                if (participant.IsDefeated || participant.SceneRoot == null)
                {
                    continue;
                }

                var body = IdleBodyOf(participant);
                if (point.x >= body.min.x && point.x <= body.max.x && point.y >= body.min.y && point.y <= body.max.y)
                {
                    return participant;
                }
            }

            return null;
        }
    }
}
