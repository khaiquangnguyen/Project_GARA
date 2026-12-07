using UnityEngine;

namespace GARA.Combat
{
    // One turn-order slot's own visual. Owns how "this is the current turn"
    // vs. "queued" is shown — today the portrait for the current turn and the
    // queued portrait otherwise — so CombatSceneManager never needs to change
    // when the effect does.
    [RequireComponent(typeof(SpriteRenderer))]
    public class TurnAvatar : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Sprite _currentPortrait;
        private Sprite _queuedPortrait;
        private bool _isCurrent;

        private void Reset()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        // A null queued portrait falls back to the current one.
        public void SetPortraits(Sprite current, Sprite queued)
        {
            _currentPortrait = current;
            _queuedPortrait = queued != null ? queued : current;
            Apply();
        }

        public void SetCurrent(bool isCurrent)
        {
            _isCurrent = isCurrent;
            Apply();
        }

        private void Apply()
        {
            var sprite = _isCurrent ? _currentPortrait : _queuedPortrait;
            spriteRenderer.enabled = sprite != null;
            spriteRenderer.sprite = sprite;
        }
    }
}
