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

namespace PeterHan.StockBugFix {
	/// <summary>
	/// Applied to CancellableMove to fix the Klei bug "MoveTo errand is ignored by duplicants in a
	/// rare edge case" (an errand that no Duplicant ever picks up again until the game is saved
	/// and loaded).
	///
	/// A Move To placer (CancellableMove) owns exactly one MovePickupableChore at a time, in its
	/// private fetchChore field, and keeps it alive by recreating it from OnChoreEnd. But
	/// StandardChoreBase.End only calls the onEnd callback when the chore has a driver. When one
	/// chunk of a multi-chunk move is cancelled (OnCancel(Movable): the player cancels the move
	/// on one chunk, a chunk is destroyed, ...) while no Duplicant is running the chore, OnCancel
	/// cancels the shared chore - removing it from the chore provider - without calling
	/// OnChoreEnd, and destroys the placer only if no movables are left. The other chunks stay
	/// marked for move, but fetchChore now points at a dead chore that is in no provider, so
	/// nobody ever sees the errand (not even newly spawned Duplicants). Loading a save recreates
	/// the chore in CancellableMove.OnSpawn, which is why saving and loading "fixes" it.
	///
	/// This postfix does what OnChoreEnd would have done: if movables remain and the chore was
	/// removed from its provider, it creates a new chore for the next movable. When the chore
	/// had a driver, the base game already recreated it via OnChoreEnd and nothing is done.
	/// </summary>
	[HarmonyPatch(typeof(CancellableMove), nameof(CancellableMove.OnCancel), typeof(Movable))]
	public static class CancellableMove_OnCancel_Patch {
		private static readonly AccessTools.FieldRef<CancellableMove, MovePickupableChore>
			FETCH_CHORE = AccessTools.FieldRefAccess<CancellableMove, MovePickupableChore>(
			"fetchChore");

		internal static bool Prepare() {
			return StockBugFixOptions.Instance.FixMoveToErrand;
		}

		/// <summary>
		/// Applied after OnCancel runs.
		/// </summary>
		internal static void Postfix(CancellableMove __instance) {
			// The placer destroys itself when nothing is left to move
			if (__instance != null && __instance.movingObjects.Count > 0) {
				var chore = FETCH_CHORE(__instance);
				if (chore == null || chore.provider == null) {
					var next = __instance.GetNextTarget();
					if (next != null)
						FETCH_CHORE(__instance) = new MovePickupableChore(__instance, next,
							__instance.OnChoreEnd);
				}
			}
		}
	}
}
