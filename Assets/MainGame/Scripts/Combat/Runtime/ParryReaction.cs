using System;
using GARA.Input;

namespace GARA.Combat
{
    // One parry reaction minigame, ticked on unscaled time by
    // CombatSceneManager.Parry while time is slowed; each correct input
    // plays the swing on by a step.
    internal abstract class ParryReaction
    {
        public bool IsResolved { get; protected set; }
        public bool Succeeded { get; protected set; }

        // Dev-only (Character Test window): the reaction enters the
        // defender's inputs itself. Perfect enters the code right;
        // RandomFail always fails, with a wrong input at a random point.
        public AutoPlayMode AutoPlay { get; set; }

        // Real-time cap: the reaction fails if still open after this.
        public abstract float MaxSeconds { get; }

        // Inputs the reaction asks for.
        public abstract int InputCount { get; }

        // Raised on each correct input.
        public event Action InputCleared;

        public abstract void Begin();

        public abstract void Tick(float deltaSeconds);

        // Fails the reaction (time ran out).
        public abstract void Abort();

        // Hides its UI and frees what it built.
        public abstract void End();

        protected void RaiseInputCleared()
        {
            InputCleared?.Invoke();
        }

        // Index of the input an auto-failed reaction gets wrong, or -1 when
        // it plays through.
        protected int PickAutoFailIndex(int inputCount)
        {
            return AutoPlay == AutoPlayMode.RandomFail && inputCount > 0 ? UnityEngine.Random.Range(0, inputCount) : -1;
        }

        // Any token of inputMap other than expected.
        protected static InputToken WrongInput(InputTokenMap inputMap, InputToken expected)
        {
            if (inputMap != null)
            {
                foreach (var entry in inputMap.Entries)
                {
                    if (entry.token != expected)
                    {
                        return entry.token;
                    }
                }
            }

            return new InputToken(expected.Id + 1);
        }
    }
}
