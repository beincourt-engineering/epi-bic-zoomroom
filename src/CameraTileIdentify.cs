using System;
using System.Collections.Generic;
using System.Linq;

namespace PepperDash.Essentials.Plugins
{
	/// <summary>
	/// Works out which camera each tile is when the cameras were already on as the meeting started: their
	/// tiles join together and Zoom's numbers are not tied to a camera, so with one camera off (a room whose
	/// cameras take turns) a tile could take the name of the camera that is off. One unknown tile and one
	/// unmatched camera belong together; with more, one camera is turned off and on again, and the tile that
	/// comes back is that camera. With every camera on, tiles are placed by Zoom's number as before.
	/// No Crestron or SDK dependencies, so it is unit tested.
	/// </summary>
	internal static class CameraTileIdentify
	{
		internal enum Step { None, Assign, Cycle }

		/// <param name="inputs">Every multi-camera input, in tile order, and whether its camera is on.</param>
		/// <param name="knownInputs">Inputs whose tile is known.</param>
		/// <param name="unknownTiles">Tiles in the meeting whose camera is not known.</param>
		public static Step Next(IEnumerable<KeyValuePair<string, bool>> inputs, IEnumerable<string> knownInputs, int unknownTiles, out string input)
		{
			input = null;
			var all = (inputs ?? Enumerable.Empty<KeyValuePair<string, bool>>()).ToList();
			if (all.Count == 0 || all.All(i => i.Value)) return Step.None;

			var known = new HashSet<string>(knownInputs ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
			var unmatched = all.Where(i => i.Value && !known.Contains(i.Key)).Select(i => i.Key).ToList();
			if (unmatched.Count == 0 || unmatched.Count != unknownTiles) return Step.None;

			input = unmatched[unmatched.Count - 1];
			return unmatched.Count == 1 ? Step.Assign : Step.Cycle;
		}
	}
}
