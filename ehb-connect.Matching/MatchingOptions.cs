namespace ehb_connect.Matching
{
    /// <summary>
    /// All scores, weights and penalties of the hierarchy matcher in one place, so they can be
    /// tuned (or bound from configuration) without code changes.
    /// </summary>
    /// <remarks>
    /// Formulas, per project skill p and the best student skill s:
    /// <code>
    /// relation      = score of the strongest relationship between s and p (Exact … SameGroup), else 0
    /// levelFactor   = 1                                        if p has no MinLevel or s.Level ≥ MinLevel
    ///               = UnknownLevelFactor                       if s has no level
    ///               = max(0, 1 − LevelShortfallPenalty × (MinLevel − s.Level))   otherwise
    /// skillScore    = relation × levelFactor                   (best over all confirmed student skills)
    ///
    /// baseWeight    = p.Weight if 0 &lt; p.Weight ≤ MaxWeight, else DefaultWeight
    /// weight        = baseWeight × (p.IsRequired ? RequiredWeightMultiplier : 1)
    /// average       = Σ weight × skillScore / Σ weight
    /// missing       = number of required skills with skillScore ≤ MissingRequiredThreshold
    /// projectScore  = average × (1 − MissingRequiredPenalty) ^ missing
    /// </code>
    /// </remarks>
    public sealed class MatchingOptions
    {
        public double ExactScore { get; set; } = 1.0;
        public double ParentChildScore { get; set; } = 0.7;
        public double SiblingScore { get; set; } = 0.5;
        public double EssentialRelationScore { get; set; } = 0.4;
        public double SameGroupScore { get; set; } = 0.3;

        /// <summary>Highest usable weight of a project skill. Above it, <see cref="DefaultWeight"/> is used.</summary>
        public const double MaxWeight = 10;

        /// <summary>Weight of a project skill without a usable weight of its own (0 &lt; weight ≤ <see cref="MaxWeight"/>).</summary>
        public double DefaultWeight { get; set; } = 1.0;

        /// <summary>Required skills count this many times as much as optional ones.</summary>
        public double RequiredWeightMultiplier { get; set; } = 2.0;

        /// <summary>A required skill scoring at or below this counts as missing. 0 = only "no match at all".</summary>
        public double MissingRequiredThreshold { get; set; } = 0.0;

        /// <summary>Each missing required skill multiplies the project score by (1 − this).</summary>
        public double MissingRequiredPenalty { get; set; } = 0.25;

        /// <summary>Score lost per level below the project's minimum level.</summary>
        public double LevelShortfallPenalty { get; set; } = 0.25;

        /// <summary>Level factor when the project sets a minimum level but the student skill has no level.</summary>
        public double UnknownLevelFactor { get; set; } = 0.5;

        /// <summary>Throws when a value is out of range. Called by the matcher's constructor.</summary>
        public void Validate()
        {
            InUnitRange(ExactScore, nameof(ExactScore));
            InUnitRange(ParentChildScore, nameof(ParentChildScore));
            InUnitRange(SiblingScore, nameof(SiblingScore));
            InUnitRange(EssentialRelationScore, nameof(EssentialRelationScore));
            InUnitRange(SameGroupScore, nameof(SameGroupScore));
            InUnitRange(MissingRequiredThreshold, nameof(MissingRequiredThreshold));
            InUnitRange(MissingRequiredPenalty, nameof(MissingRequiredPenalty));
            InUnitRange(LevelShortfallPenalty, nameof(LevelShortfallPenalty));
            InUnitRange(UnknownLevelFactor, nameof(UnknownLevelFactor));
            Positive(DefaultWeight, nameof(DefaultWeight));
            Positive(RequiredWeightMultiplier, nameof(RequiredWeightMultiplier));
        }

        internal MatchingOptions Copy() => (MatchingOptions)MemberwiseClone();

        private static void InUnitRange(double value, string name)
        {
            if (!(value >= 0 && value <= 1))
            {
                throw new ArgumentOutOfRangeException(name, value, "Must be between 0 and 1.");
            }
        }

        private static void Positive(double value, string name)
        {
            if (!(value > 0) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, value, "Must be a positive number.");
            }
        }
    }
}
