using System;
using Newtonsoft.Json;

namespace PepperDash.Essentials.Plugins
{
    /// <summary>
    /// What the controller knows about pairing, gathered without any SDK call so it can be read from
    /// anywhere (including right after an SDK callback). See docs/panel-activation-and-resync.md.
    /// </summary>
    public sealed class PairingFacts
    {
        /// <summary>The controller believes the room is connected (SDK event or health probe).</summary>
        public bool IsConnected { get; set; }

        /// <summary>A pair or repair request is out and its answer timer is running.</summary>
        public bool AwaitingAnswer { get; set; }

        /// <summary>The reconnect loop has an attempt scheduled.</summary>
        public bool ReconnectScheduled { get; set; }

        /// <summary>The SDK holds a stored pairing (last known; refreshed outside SDK callbacks).</summary>
        public bool HasStoredPairing { get; set; }

        /// <summary>The last request was an activation code (false: the stored pairing).</summary>
        public bool LastRequestUsedCode { get; set; }

        /// <summary>Zoom's last PairRoomResult code, or null before any answer.</summary>
        public int? LastResultCode { get; set; }

        /// <summary>The last request got no answer within the answer timeout.</summary>
        public bool LastRequestUnanswered { get; set; }

        /// <summary>Refusals of the stored pairing in a row.</summary>
        public int ConsecutiveRefusals { get; set; }

        public bool CodeConfigured { get; set; }
        public bool CodeUsed { get; set; }

        /// <summary>The activation code in the configuration file.</summary>
        public string ConfiguredCode { get; set; }

        /// <summary>The activation code most recently sent to Zoom (configured or typed on the panel).</summary>
        public string LastCodeSent { get; set; }

        public DateTime? LastAttemptUtc { get; set; }
        public DateTime? NextRetryUtc { get; set; }

        /// <summary>The pairing problem text the monitor carries for Court Central (stored-pairing refusals).</summary>
        public string PairingProblem { get; set; }
    }


    /// <summary>
    /// The <c>zoomRoomConnection</c> object the panel reads from the Zoom Room device state. Key names are
    /// the contract with beincourt-pv2-react-app; see docs/panel-activation-and-resync.md.
    /// </summary>
    public sealed class PanelConnectionState
    {
        [JsonProperty("connection")] public string Connection { get; set; }
        [JsonProperty("pairing")] public string Pairing { get; set; }
        [JsonProperty("message")] public string Message { get; set; }
        [JsonProperty("lastResultCode")] public int? LastResultCode { get; set; }
        [JsonProperty("lastAttemptAt")] public string LastAttemptAt { get; set; }
        [JsonProperty("nextRetryAt")] public string NextRetryAt { get; set; }
        [JsonProperty("codeConfigured")] public bool CodeConfigured { get; set; }
        [JsonProperty("codeUsed")] public bool CodeUsed { get; set; }
        [JsonProperty("activationCode")] public string ActivationCode { get; set; }
        [JsonProperty("lastCodeSent")] public string LastCodeSent { get; set; }
        [JsonProperty("lastAction")] public string LastAction { get; set; }
        [JsonProperty("lastActionResult")] public string LastActionResult { get; set; }
        [JsonProperty("lastActionAt")] public string LastActionAt { get; set; }
    }

    /// <summary>The result of a panel action, sent back to the panel with the state.</summary>
    public static class PanelActionResult
    {
        public const string Sent = "sent";
        public const string InvalidCode = "invalidCode";
        public const string Busy = "busy";
        public const string NotPaired = "notPaired";
        public const string NotConnected = "notConnected";
        public const string Failed = "failed";
    }

    /// <summary>Pure rules for the panel's Zoom Room connection card: code checks, state names and words.</summary>
    public static class PanelPairing
    {
        /// <summary>Zoom's PairRoomResult code for a request that timed out with no internet route.</summary>
        public const int NoInternetCode = 100006000;

        public const string ConnectionConnected = "connected";
        public const string ConnectionConnecting = "connecting";
        public const string ConnectionDisconnected = "disconnected";

        public const string PairingPaired = "paired";
        public const string PairingNotActivated = "notActivated";
        public const string PairingInProgress = "pairing";
        public const string PairingRefused = "refused";
        public const string PairingNoInternet = "noInternet";

        /// <summary>
        /// Checks an activation code typed on the panel and returns it as XXXX-XXXX-XXXX-XXXX (the form
        /// configs carry), or null when it is not 16 digits. Dashes and spaces are allowed anywhere.
        /// </summary>
        public static string NormalizeActivationCode(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            var digits = new char[16];
            var n = 0;
            foreach (var c in input)
            {
                if (c == '-' || c == ' ') continue;
                if (c < '0' || c > '9' || n == 16) return null;
                digits[n++] = c;
            }
            if (n != 16) return null;
            var s = new string(digits);
            return string.Format("{0}-{1}-{2}-{3}", s.Substring(0, 4), s.Substring(4, 4), s.Substring(8, 4), s.Substring(12, 4));
        }

        /// <summary>The last four digits only, for logs: a code is never logged in full.</summary>
        public static string MaskActivationCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return "(none)";
            var tail = code.Length <= 4 ? code : code.Substring(code.Length - 4);
            return "****-" + tail;
        }

        public static string Connection(PairingFacts f)
        {
            if (f.IsConnected) return ConnectionConnected;
            if (f.AwaitingAnswer || f.ReconnectScheduled) return ConnectionConnecting;
            return ConnectionDisconnected;
        }

        public static string Pairing(PairingFacts f)
        {
            if (f.IsConnected) return PairingPaired;
            if (f.AwaitingAnswer) return PairingInProgress;
            if (f.LastResultCode == NoInternetCode) return PairingNoInternet;
            if (f.ConsecutiveRefusals > 0) return PairingRefused;
            if (f.LastRequestUsedCode && f.LastResultCode.HasValue && f.LastResultCode.Value != 0) return PairingRefused;
            if (f.HasStoredPairing) return PairingPaired;
            return PairingNotActivated;
        }

        /// <summary>The plain-language line the panel shows under the state.</summary>
        public static string Message(PairingFacts f)
        {
            switch (Pairing(f))
            {
                case PairingInProgress:
                    return f.LastRequestUsedCode ? "Activating the Zoom Room..." : "Reconnecting to the Zoom Room...";
                case PairingNoInternet:
                    return "Zoom did not answer: check that the Zoom Room PC has an internet route to Zoom, then try again.";
                case PairingRefused:
                    if (f.LastRequestUsedCode)
                        return string.Format("Zoom refused the activation code (Zoom code {0}). Get a new code from the Zoom admin portal and enter it here.", f.LastResultCode);
                    return string.IsNullOrEmpty(f.PairingProblem)
                        ? "Zoom refused the stored pairing. Enter a new activation code."
                        : f.PairingProblem;
                case PairingNotActivated:
                    if (f.LastRequestUnanswered)
                        return "Zoom did not answer the activation request. Check the Zoom Room PC is on and has internet, then try again.";
                    if (f.CodeConfigured && f.CodeUsed)
                        return "The activation code in the configuration has already been used. Enter a new activation code.";
                    return "This Zoom Room is not activated. Enter its activation code.";
                case PairingPaired:
                    return f.IsConnected ? ConnectionMessage.Connected : ConnectionMessage.Reconnecting;
                default:
                    return string.Empty;
            }
        }

        /// <summary>Builds the panel's state object. Times are ISO 8601 UTC; the panel shows local time.</summary>
        public static PanelConnectionState ToState(PairingFacts f, string lastAction, string lastActionResult, DateTime? lastActionUtc)
        {
            return new PanelConnectionState
            {
                Connection = Connection(f),
                Pairing = Pairing(f),
                Message = Message(f),
                LastResultCode = f.LastResultCode,
                LastAttemptAt = Iso(f.LastAttemptUtc),
                NextRetryAt = f.IsConnected ? null : Iso(f.NextRetryUtc),
                CodeConfigured = f.CodeConfigured,
                CodeUsed = f.CodeUsed,
                ActivationCode = string.IsNullOrEmpty(f.ConfiguredCode) ? null : f.ConfiguredCode,
                LastCodeSent = string.IsNullOrEmpty(f.LastCodeSent) ? null : f.LastCodeSent,
                LastAction = lastAction,
                LastActionResult = lastActionResult,
                LastActionAt = Iso(lastActionUtc),
            };
        }

        private static string Iso(DateTime? utc) =>
            utc.HasValue ? DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) : null;
    }
}
