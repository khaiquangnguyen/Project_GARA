using GARA.Characters;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Characters.Gambler
{
    // Each press the player takes plays the move at once with one press of
    // the game (an IPerPressGame), until they stop. See
    // PerPressGambleLiveSkillInputSession.
    [CreateAssetMenu(menuName = "GARA/Characters/Gambler/Per Press Gamble Card", fileName = "PerPressGambleCard")]
    public class PerPressGambleSkillCard : GamblerSkillCard
    {
        private const string PressGroup = "Per Press";

        [Tooltip("Most shots (or tosses) in the run; 0 = the game's cap (0 there too = no cap).")]
        [BoxGroup(PressGroup)]
        [FormerlySerializedAs("qteCount")]
        [Min(0)]
        public int maxPresses;

        [Tooltip("Each press spends a Slot Machine coin, so the run stops when the coins run out; none = the card can't be played.")]
        [BoxGroup(PressGroup)]
        public bool spendsSlotCoins;

        [Tooltip("Shots (or tosses) each press fires on its own, one after another.")]
        [BoxGroup(PressGroup)]
        [Min(1)]
        public int burst = 1;

        [Tooltip("The run ends on its own after a press that lands (e.g. the shot that fires).")]
        [BoxGroup(PressGroup)]
        public bool stopsOnLanded;

        [Tooltip("Slot Machine coins lost on each press that doesn't land (e.g. a whiffed shot), while any are banked.")]
        [BoxGroup(PressGroup)]
        [Min(0)]
        public int coinsPerWhiff;

        // 0 = no cap.
        public int MaxPressesFor(IPerPressGame perPress)
        {
            return maxPresses > 0 ? maxPresses : perPress.MaxPresses;
        }

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            var purse = host.Passives != null && host.Passives.TryGetState<SlotMachineState>(out var state) ? state : null;
            return new PerPressGambleLiveSkillInputSession(DecisionFor(host), this, TieringOf(host), purse);
        }

        public override bool CanUse(ICombatTarget user)
        {
            return !spendsSlotCoins || SlotMachineState.Of(user) is { Coins: > 0 };
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            if (game != null && !(game is IPerPressGame))
            {
                Debug.LogWarning($"{name}: PerPressGambleSkillCard needs an {nameof(IPerPressGame)} game.", this);
            }
        }
    }
}
