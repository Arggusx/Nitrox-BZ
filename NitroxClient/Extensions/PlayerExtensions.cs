namespace NitroxClient.Extensions;

public static class PlayerExtensions
{
#if BELOWZERO
    /// <summary>
    ///     Below Zero's <see cref="Player.SetCurrentSub(SubRoot)" /> has no "forced" parameter because it always applies the change,
    ///     which matches Subnautica's behaviour when forced is true.
    /// </summary>
    public static void SetCurrentSub(this Player player, SubRoot sub, bool forced)
    {
        player.SetCurrentSub(sub);
    }

    extension(Player self)
    {
        /// <summary>
        ///     Below Zero stores "out of water inside a precursor (alien) building" in <c>forceWalkMotorMode</c>.
        ///     Named like Subnautica's field so shared code compiles for both games.
        /// </summary>
        public bool precursorOutOfWater
        {
            get => self.forceWalkMotorMode;
            set => self.SetPrecursorOutOfWater(value);
        }
    }
#endif
}
