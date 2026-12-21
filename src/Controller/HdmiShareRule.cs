namespace PepperDash.Essentials.Plugins
{
    /// <summary>
    /// Rules for sharing the Zoom Room's HDMI content input (Zoom's "black magic" cable share).
    /// The room re-routes the content input several times while a share runs (annotation starting or
    /// stopping, a new source in View All), and each re-route asks for the share again. The Zoom Room
    /// refuses a start while its HDMI share is already on, and before this rule each refusal counted as
    /// a failed command, so two in a row set off a connection health check during a normal annotation
    /// start (JSC, 2026-12-21).
    /// </summary>
    public static class HdmiShareRule
    {
        /// <summary>
        /// True when a start request can be skipped: the HDMI share is on and this plugin started it
        /// (and has not stopped it since). A share the plugin stopped, or one that dropped by itself,
        /// is started again.
        /// </summary>
        /// <param name="isSharingHdmi">The Zoom Room reports its HDMI input is being shared.</param>
        /// <param name="weRequestedHdmiSharing">This plugin asked for the HDMI share and has not stopped it.</param>
        public static bool SkipStart(bool isSharingHdmi, bool weRequestedHdmiSharing) =>
            isSharingHdmi && weRequestedHdmiSharing;

        /// <summary>
        /// Whether a refused HDMI share call says anything about the link to the Zoom Room. It does
        /// not: the Zoom Room refuses it when the share is already on or the input has no signal, while
        /// the link is fine, so it never counts toward the connection health check.
        /// </summary>
        public static bool RefusalCountsAsConnectionFailure => false;
    }
}
