using System;

namespace PepperDash.Essentials.Plugins
{
	/// <summary>
	/// Zoom Room activation and resync from the touch panel (docs/panel-activation-and-resync.md). These
	/// work whether or not the room is connected: the panel needs them most when it is not.
	/// </summary>
	public partial class ZoomRoom
	{
		/// <summary>Raised whenever anything the panel's connection card shows changes.</summary>
		public event EventHandler PanelPairingStatusChanged
		{
			add { _controller.PairingStatusChanged += value; }
			remove { _controller.PairingStatusChanged -= value; }
		}

		/// <summary>What the panel's connection card shows.</summary>
		public PairingFacts GetPanelPairingFacts() => _controller.GetPairingFacts();

		/// <summary>Pairs with an activation code typed on the panel.</summary>
		public string ActivateFromPanel(string activationCode) => _controller.ActivateFromPanel(activationCode);

		/// <summary>Reconnects with the stored pairing now (health probe while connected).</summary>
		public string ReconnectNowFromPanel() => _controller.ReconnectNow();

		/// <summary>Clears the stored pairing.</summary>
		public string UnpairFromPanel() => _controller.UnpairFromPanel();

		/// <summary>Restarts the Zoom Room PC.</summary>
		public string RestartZoomRoomFromPanel() => _controller.RestartZoomRoomFromPanel();
	}
}
