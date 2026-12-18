/*
 * Copyright 2026 Peter Han
 * Permission is hereby granted, free of charge, to any person obtaining a copy of this software
 * and associated documentation files (the "Software"), to deal in the Software without
 * restriction, including without limitation the rights to use, copy, modify, merge, publish,
 * distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
 * Software is furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all copies or
 * substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
 * BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
 * NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
 * DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
 * FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
 */

using HarmonyLib;
using System.Reflection;

namespace PeterHan.StockBugFix {
	/// <summary>
	/// Applied to OverlayModes.Mode to fix the Klei bug "Unreachable builds/digs are not
	/// highlighted" for buildings under construction (the reported case is wires and other
	/// overlay-tracked buildings).
	///
	/// Whether a build site is reachable is tracked by a ReachabilityMonitor, which only raises
	/// its "reachable changed" event when the state flips. Constructable.OnReachableChanged
	/// responds to that event, and only then, by setting the animation tint to the unreachable
	/// (or valid location) colour. Every overlay resets the tint of the buildings it tracks to
	/// white (OverlayModes.Mode.ResetDisplayValues) - when the overlay is closed, and also for
	/// anything that scrolls off screen while an overlay is open. A site which stays unreachable
	/// never raises another event, so after any overlay switch (or after the site is scrolled out
	/// of view with an overlay on) it is drawn as an ordinary buildable site, even though its
	/// "unreachable" status item remains.
	///
	/// This postfix re-applies the colour Constructable.OnReachableChanged would have set, taken
	/// from the same data (the Reachable tag the monitor maintains), after each reset.
	/// </summary>
	[HarmonyPatch]
	public static class OverlayModes_Mode_ResetDisplayValues_Patch {
		internal static bool Prepare() {
			return StockBugFixOptions.Instance.FixUnreachableHighlight;
		}

		internal static MethodBase TargetMethod() {
			return typeof(OverlayModes.Mode).GetMethod("ResetDisplayValues", BindingFlags.
				Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] {
				typeof(KBatchedAnimController) }, null);
		}

		/// <summary>
		/// Applied after the display values of a controller are reset.
		/// </summary>
		internal static void Postfix(KBatchedAnimController controller) {
			if (controller != null && controller.TryGetComponent(out Constructable _) &&
					controller.TryGetComponent(out KPrefabID id)) {
				var colours = Game.Instance.uiColours.Build;
				controller.TintColour = id.HasTag(GameTags.Reachable) ? colours.
					validLocation : colours.unreachable;
			}
		}
	}
}
