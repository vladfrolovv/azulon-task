namespace AzulonTask.Items
{
    public enum OutcomeMood
    {
        Neutral = 0,
        Good = 1,
        Bad = 2,
    }

    /// <summary>The effect of one rule on one item's payout, with a short note for the player.</summary>
    public readonly struct RuleOutcome
    {
        public static readonly RuleOutcome None = new(1f, 0, null, OutcomeMood.Neutral);

        public readonly float Multiplier;
        public readonly int Bonus;
        public readonly string Note;
        public readonly OutcomeMood Mood;

        public RuleOutcome(float multiplier, int bonus, string note, OutcomeMood mood)
        {
            Multiplier = multiplier;
            Bonus = bonus;
            Note = note;
            Mood = mood;
        }

        public bool IsNone => Multiplier == 1f && Bonus == 0 && string.IsNullOrEmpty(Note);

        public static RuleOutcome Good(string note, float multiplier = 1f, int bonus = 0) => new(multiplier, bonus, note, OutcomeMood.Good);
        public static RuleOutcome Bad(string note, float multiplier = 1f, int bonus = 0) => new(multiplier, bonus, note, OutcomeMood.Bad);
    }
}
