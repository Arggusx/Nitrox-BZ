namespace NitroxClient.Extensions;

internal static class PingInstanceExtensions
{
    extension(PingInstance self)
    {
        /// <summary>
        ///     If true, ping instance should not be synchronized to remote players.
        /// </summary>
        public bool IsLocalOnly
        {
            set => self._id = "local";
            get => self._id == "local";
        }
#if BELOWZERO

        /// <summary>
        ///     Below Zero has no Initialize method, its Start method does the same work (assign an id and register the ping).
        /// </summary>
        public void Initialize()
        {
            if (!self.initialized)
            {
                self.Start();
            }
        }
#endif
    }
}
