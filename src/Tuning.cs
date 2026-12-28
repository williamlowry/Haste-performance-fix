using System;
using System.Reflection;

namespace PerformanceIncrease
{
	/// <summary>Whether the fixes apply right now.</summary>
	internal static class Tuning
	{
		private static bool _searched;
		private static Func<object> _road;
		private static Func<bool> _first;

		/// <summary>In a run, unless switched off or left to True Endless.</summary>
		public static bool On => Settings.Fixes && RunHandler.InRun && !TrueEndlessRuns;

		/// <summary>
		/// The True Endless mod has all of this built in, for levels that it joins together itself.
		/// While it keeps a run going, this mod stands back.
		/// </summary>
		public static bool TrueEndlessRuns
		{
			get
			{
				if (!_searched)
				{
					_searched = true;
					Search();
				}
				return _road != null && (_road() != null || _first());
			}
		}

		private static void Search()
		{
			try
			{
				const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
				foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
				{
					if (assembly.GetName().Name != "TrueEndless")
						continue;
					Type director = assembly.GetType("TrueEndless.Director");
					MethodInfo current = director?.GetProperty("Current", any)?.GetGetMethod(true);
					MethodInfo first = director?.GetProperty("WatchingFirst", any)?.GetGetMethod(true);
					if (current == null)
						continue;
					_first = first == null ? () => false : (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), first);
					_road = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>), current);
				}
			}
			catch (Exception e)
			{
				Log.Warn("can't tell what True Endless does: " + e.Message);
			}
		}
	}
}
