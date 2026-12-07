using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Characters.Gambler
{
    // The keys every Gambler card decides with: more takes another press
    // (a card, a coin, a pull), stand stops, and alternating left/right puts
    // time back on the bar.
    [Serializable]
    public class GambleDecisionInput
    {
        public InputAction more;

        public InputAction stand;

        public InputAction left;

        public InputAction right;

        [Tooltip("Seconds put back on the bar per left/right switch; never past full.")]
        [Min(0f)]
        public float secondsPerSwitch = 0.15f;

        [Tooltip("Seconds the AI takes over each decision.")]
        [Min(0f)]
        public float aiThinkSeconds = 0.5f;

        [Tooltip("Per-press cards: chance the AI takes another press.")]
        [Range(0f, 1f)]
        public float aiPressChance = 0.75f;

        public GambleDecisionInput()
        {
            more = new InputAction("More", InputActionType.Button, "<Keyboard>/space");
            stand = new InputAction("Stand", InputActionType.Button, "<Keyboard>/enter");
            stand.AddBinding("<Keyboard>/numpadEnter");
            stand.AddBinding("<Keyboard>/escape");
            left = new InputAction("Left", InputActionType.Button, "<Keyboard>/a");
            right = new InputAction("Right", InputActionType.Button, "<Keyboard>/d");
        }

        public void Enable()
        {
            more.Enable();
            stand.Enable();
            left.Enable();
            right.Enable();
        }

        public void Disable()
        {
            more.Disable();
            stand.Disable();
            left.Disable();
            right.Disable();
        }
    }
}
