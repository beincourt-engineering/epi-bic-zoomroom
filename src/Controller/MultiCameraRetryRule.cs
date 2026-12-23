namespace PepperDash.Essentials.Plugins
{
    /// <summary>
    /// Rules for a camera Zoom refuses to add to multi-camera because it is at its limit. Zoom goes on
    /// counting a camera for a moment after it is deselected, so swapping one camera for another gets the new
    /// one refused at first (Alaska Nesbett 204, 2026-12-23). It is tried again until the place is free.
    /// </summary>
    public static class MultiCameraRetryRule
    {
        /// <summary>The SDK's answer when multi-camera already has as many cameras as it takes.</summary>
        public const int LimitReached = 137;

        /// <summary>Time between tries.</summary>
        public const int RetryDelayMs = 500;

        /// <summary>After this many tries the room really does have too many cameras on.</summary>
        public const int MaxRetries = 12;

        /// <summary>Whether to try again after <paramref name="code"/>, given the tries already made.</summary>
        public static bool ShouldRetry(int code, int retriesDone) => code == LimitReached && retriesDone < MaxRetries;

        /// <summary>
        /// Whether a failed select says anything about the link to the Zoom Room. At the limit it does not,
        /// and two failures in a row would otherwise start a connection health check.
        /// </summary>
        public static bool CountsAsConnectionFailure(int code) => code != LimitReached;
    }
}
