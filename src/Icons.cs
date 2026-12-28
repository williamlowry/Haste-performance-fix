using System;
using System.Collections.Generic;
using System.Reflection;
using Coffee.UIExtensions;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace PerformanceIncrease
{
	/// <summary>
	/// Every item icon comes with three particle effects. The library that draws them in the interface
	/// hands over an empty picture for each of them in every frame while there is nothing to see, and
	/// then Unity puts the whole interface together anew. That takes longer with every item: after 37 levels
	/// of an endless run it was 1.3 ms of every frame.
	/// Once an effect has been empty for a few frames, this leaves it alone until it plays again.
	/// </summary>
	internal static class Icons
	{
		private const int FramesToClear = 3;

		private static readonly Dictionary<UIParticle, int> Still = new Dictionary<UIParticle, int>();
		private static Hook _hook;

		public static void Install()
		{
			MethodInfo update = typeof(UIParticle).GetMethod("UpdateRenderers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (update != null)
				_hook = new Hook(update, new Action<Action<UIParticle>, UIParticle>(UpdateRenderers));
		}

		public static void Forget() => Still.Clear();

		private static void UpdateRenderers(Action<UIParticle> orig, UIParticle self)
		{
			if (!Tuning.On || Plays(self))
			{
				if (Still.Count > 0)
					Still.Remove(self);
				orig(self);
				return;
			}
			Still.TryGetValue(self, out int frames);
			if (frames >= FramesToClear)
				return;
			Still[self] = frames + 1;
			orig(self);
		}

		private static bool Plays(UIParticle effect)
		{
			foreach (ParticleSystem system in effect.particles)
			{
				if (system != null && (system.isPlaying || system.IsAlive(false)))
					return true;
			}
			return false;
		}
	}
}
