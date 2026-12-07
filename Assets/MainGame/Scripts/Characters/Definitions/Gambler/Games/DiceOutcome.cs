using System.Collections.Generic;

namespace GARA.Characters.Gambler
{
    public sealed class DiceOutcome : GambleOutcome
    {
        public readonly IReadOnlyList<int> Faces;
        public readonly int Sides;
        public readonly int Total;
        public readonly DiceCombo Combo;

        // Rerolls taken to reach this roll.
        public readonly int Rerolls;

        public DiceOutcome(IReadOnlyList<int> faces, int sides, int rerolls = 0)
        {
            Faces = faces;
            Sides = sides;
            Rerolls = rerolls;
            foreach (var face in faces)
            {
                Total += face;
            }

            Combo = ComboOf(faces, sides);
        }

        public override float Significance
        {
            get
            {
                var min = Faces.Count;
                var max = Faces.Count * Sides;
                return max > min ? (Total - min) / (float)(max - min) : 1f;
            }
        }

        // Three of a kind beats a straight beats a pair; two 1s are snake
        // eyes instead of a pair (three 1s are still a triple).
        private static DiceCombo ComboOf(IReadOnlyList<int> faces, int sides)
        {
            var counts = new int[sides + 1];
            var most = 0;
            var low = int.MaxValue;
            var high = int.MinValue;
            foreach (var face in faces)
            {
                counts[face]++;
                most = System.Math.Max(most, counts[face]);
                low = System.Math.Min(low, face);
                high = System.Math.Max(high, face);
            }

            if (most >= 3)
            {
                return counts[sides] >= 3 ? DiceCombo.TopTriple : DiceCombo.Triple;
            }

            if (most == 1 && faces.Count >= 3 && high - low == faces.Count - 1)
            {
                return DiceCombo.Straight;
            }

            if (counts[1] == 2)
            {
                return DiceCombo.SnakeEyes;
            }

            return most == 2 ? DiceCombo.Pair : DiceCombo.None;
        }

        public override string ToString()
        {
            return $"Dice: [{string.Join(", ", Faces)}] = {Total}{(Combo != DiceCombo.None ? $" ({Combo})" : "")}";
        }
    }
}
