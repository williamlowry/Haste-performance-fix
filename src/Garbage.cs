using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace PerformanceIncrease
{
	/// <summary>
	/// When the garbage collector runs.
	///
	/// Unity starts it whenever some 20 MB have piled up, and although it works in small steps, the last
	/// one of them costs a frame or two. Memory isn't what is short in this game. So in a level garbage
	/// stays where it is until nobody will notice (the next loading screen, the menu), or until there is
	/// really a lot of it.
	/// </summary>
	internal static class Garbage
	{
		private const long Megabyte = 1024 * 1024;
		private const long WorthAPause = 24 * Megabyte;
		private const ulong SliceNanoseconds = 1000000;

		private static bool _holding;
		private static bool _collecting;
		private static GarbageCollector.Mode _mode;
		private static ulong _slice;
		private static long _clean;
		private static long _most;
		private static float _nextLook;
		private static float _paused;

		private static long Used => GC.GetTotalMemory(false);

		public static void Hold(bool hold)
		{
			if (!hold)
			{
				if (!_holding)
					return;
				_holding = _collecting = false;
				GarbageCollector.incrementalTimeSliceNanoseconds = _slice;
				GarbageCollector.GCMode = _mode;
				return;
			}
			if (_holding)
			{
				Now();
				return;
			}
			// Also when True Endless has it in hand already.
			if (!GarbageCollector.isIncremental || GarbageCollector.GCMode != GarbageCollector.Mode.Enabled)
				return;
			try
			{
				_mode = GarbageCollector.GCMode;
				_slice = GarbageCollector.incrementalTimeSliceNanoseconds;
				GarbageCollector.incrementalTimeSliceNanoseconds = Math.Min(_slice, SliceNanoseconds);
				GarbageCollector.GCMode = GarbageCollector.Mode.Manual;
				_holding = true;
				_collecting = false;
				// Generating a level leaves a lot behind, and the loading screen is still up.
				GC.Collect();
				_clean = Used;
				_most = Math.Max(128, Math.Min(400, SystemInfo.systemMemorySize / 40)) * Megabyte;
			}
			catch (Exception e)
			{
				Log.Warn("the garbage collector goes its own way here: " + e.Message);
			}
		}

		/// <summary>Once per frame.</summary>
		public static void Update()
		{
			if (!_holding)
				return;
			if (_collecting)
			{
				if (GarbageCollector.CollectIncremental(SliceNanoseconds))
					return;
				_collecting = false;
				_clean = Used;
				return;
			}
			_paused = Time.timeScale == 0f ? _paused + Time.unscaledDeltaTime : 0f;
			if (Time.unscaledTime < _nextLook)
				return;
			_nextLook = Time.unscaledTime + 0.25f;
			long piled = Used - _clean;
			if (piled > _most)
			{
				_collecting = true;
			}
			else if (_paused > 0.4f && piled > WorthAPause)
			{
				Now();
			}
		}

		/// <summary>All of it, at a moment when nobody will notice.</summary>
		public static void Now()
		{
			if (!_holding || Used - _clean < WorthAPause)
				return;
			_collecting = false;
			GC.Collect();
			_clean = Used;
		}
	}
}
