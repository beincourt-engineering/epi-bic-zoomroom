using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using PepperDash.Core.Logging;
using PepperDash.Essentials.AppServer;
using PepperDash.Essentials.Plugins;
using ZoomRoomDevice = PepperDash.Essentials.Plugins.ZoomRoom;

namespace PepperDash.Essentials.AppServer.Messengers
{
    /// <summary>
    /// The touch panel's Zoom Room connection card: pairing state and the activate / reconnect / unpair /
    /// restart actions. Unlike <see cref="ZoomRoomMessenger"/> it answers whether or not the room is
    /// connected, because the panel needs it most when the room is not. See
    /// docs/panel-activation-and-resync.md for the contract.
    /// </summary>
    public class ZoomRoomConnectionMessenger : MessengerBase
    {
        private readonly ZoomRoomDevice _codec;
        private readonly object _actionLock = new object();
        private string _lastAction;
        private string _lastActionResult;
        private DateTime? _lastActionUtc;

        public ZoomRoomConnectionMessenger(string key, string messagePath, ZoomRoomDevice codec)
            : base(key, messagePath, codec)
        {
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        protected override void RegisterActions()
        {
            base.RegisterActions();

            AddAction("/fullStatus", (id, content) => Task.Run(() => SendStatus(id)));
            AddAction("/connection/status", (id, content) => Task.Run(() => SendStatus(id)));

            AddAction("/connection/activate", (id, content) =>
            {
                var code = content?.ToObject<MobileControlSimpleContent<string>>()?.Value;
                Run("activate", () => _codec.ActivateFromPanel(code));
            });
            AddAction("/connection/reconnectNow", (id, content) => Run("reconnectNow", _codec.ReconnectNowFromPanel));
            AddAction("/connection/unpair", (id, content) => Run("unpair", _codec.UnpairFromPanel));
            AddAction("/connection/restartZoomRoom", (id, content) => Run("restartZoomRoom", _codec.RestartZoomRoomFromPanel));

            // Raised from the controller, sometimes right after an SDK callback: post from another thread.
            _codec.PanelPairingStatusChanged += (s, e) => Task.Run(() => SendStatus(null));
        }

        // Panel actions run off the Mobile Control thread; each records its result for the panel.
        private void Run(string action, Func<string> call)
        {
            Task.Run(() =>
            {
                string result;
                try
                {
                    result = call();
                }
                catch (Exception ex)
                {
                    this.LogError(ex, "Zoom Room panel action {Action} failed: {Message}", action, ex.Message);
                    result = PanelActionResult.Failed;
                }

                lock (_actionLock)
                {
                    _lastAction = action;
                    _lastActionResult = result;
                    _lastActionUtc = DateTime.UtcNow;
                }
                this.LogInformation("Zoom Room panel action {Action}: {Result}", action, result);
                SendStatus(null);
            });
        }

        private void SendStatus(string clientId)
        {
            try
            {
                string action, result;
                DateTime? at;
                lock (_actionLock)
                {
                    action = _lastAction;
                    result = _lastActionResult;
                    at = _lastActionUtc;
                }

                var state = PanelPairing.ToState(_codec.GetPanelPairingFacts(), action, result, at);
                PostStatusMessage(new ZoomRoomConnectionStateMessage { ZoomRoomConnection = state }, clientId);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Error sending Zoom Room connection status: {Message}", ex.Message);
            }
        }
    }

    /// <summary>Device-state payload carrying the panel's Zoom Room connection card.</summary>
    public class ZoomRoomConnectionStateMessage : DeviceStateMessageBase
    {
        [JsonProperty("zoomRoomConnection", NullValueHandling = NullValueHandling.Ignore)]
        public PanelConnectionState ZoomRoomConnection { get; set; }
    }
}
