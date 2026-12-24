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
using System;
using System.Collections;
using System.Collections.Generic;

namespace PeterHan.StockBugFix {
	/// <summary>
	/// Fixes resource amounts which stay "..." after viewing a planetoid with no items.
	///
	/// While the viewed world has no valid resource count (WorldInventory.HasValidCount, which
	/// never becomes true on a world with no items), the pinned resources panel and the All
	/// Resources screen write "..." over the amounts. Both only write an amount again when it
	/// differs from the last amount written, and writing "..." does not clear that last amount.
	/// Back on the original world, every resource with an unchanged amount keeps showing "...".
	///
	/// These patches forget the last amount whenever "..." is written, so the amount is written
	/// again as soon as there is a valid count.
	/// </summary>
	internal static class ResourceAmountFix {
		/// <summary>
		/// Never equal to any amount, so the next comparison always reports a change.
		/// </summary>
		internal const float FORGET = float.NaN;
	}

	/// <summary>
	/// Applied to PinnedResourcesPanel to forget the last amount of a row showing "...".
	/// </summary>
	[HarmonyPatch(typeof(PinnedResourcesPanel), "RefreshLine")]
	public static class PinnedResourcesPanel_RefreshLine_Patch {
		internal static bool Prepare() {
			return StockBugFixOptions.Instance.FixResourceAmounts;
		}

		/// <summary>
		/// Applied after RefreshLine runs.
		/// </summary>
		internal static void Postfix(Tag tag, WorldInventory inventory,
				Dictionary<Tag, PinnedResourcesPanel.PinnedResourceRow> ___rows) {
			if (!inventory.HasValidCount && ___rows.TryGetValue(tag, out var row))
				row.CheckAmountChanged(ResourceAmountFix.FORGET, true);
		}
	}

	/// <summary>
	/// Applied to AllResourcesScreen to forget the last amounts of the rows showing "...".
	/// </summary>
	[HarmonyPatch(typeof(AllResourcesScreen), nameof(AllResourcesScreen.RefreshRows))]
	public static class AllResourcesScreen_RefreshRows_Patch {
		/// <summary>
		/// The last amount fields of a row. The row classes are private.
		/// </summary>
		private static readonly AccessTools.FieldRef<object, float>[] LAST_AMOUNTS =
			Array.ConvertAll(new[] { "oldAvailableResourceAmount", "oldTotalResourceAmount",
				"oldReserverResourceAmount" }, name => AccessTools.FieldRefAccess<float>(
				AccessTools.Inner(typeof(AllResourcesScreen), "ScreenRowBase"), name));

		private static void Forget(IDictionary rows) {
			foreach (object row in rows.Values)
				foreach (var lastAmount in LAST_AMOUNTS)
					lastAmount(row) = ResourceAmountFix.FORGET;
		}

		internal static bool Prepare() {
			return StockBugFixOptions.Instance.FixResourceAmounts;
		}

		/// <summary>
		/// Applied after RefreshRows runs.
		/// </summary>
		internal static void Postfix(IDictionary ___resourceRows, IDictionary ___categoryRows) {
			var world = ClusterManager.Instance.activeWorld;
			if (world != null && !world.worldInventory.HasValidCount) {
				Forget(___resourceRows);
				Forget(___categoryRows);
			}
		}
	}
}
