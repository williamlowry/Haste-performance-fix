using System;
using Landfall.Modding;
using UnityEngine;

namespace PerformanceIncrease
{
	/// <summary>
	/// Fixes for things in the game that cost more time than they have to. Levels, scores and rules
	/// stay the same.
	/// </summary>
	[LandfallPlugin]
	public static class Plugin
	{
		static Plugin()
		{
			try
			{
				Hooks.Install();
				var go = new GameObject("PerformanceIncrease") { hideFlags = HideFlags.HideAndDontSave };
				UnityEngine.Object.DontDestroyOnLoad(go);
				go.AddComponent<Runner>();
			}
			catch (Exception e)
			{
				Log.Error("could not start", e);
			}
		}
	}

	internal sealed class Runner : MonoBehaviour
	{
		private bool _cares;

		private void Update()
		{
			if (GM_Run.instance == null || !RunHandler.InRun || !Settings.Fixes)
				Garbage.Hold(false);
			Garbage.Update();
			Sleep.Update();
			bool on = Tuning.On;
			if (on == _cares)
				return;
			_cares = on;
			Sounds.Care(on);
		}
	}
}
