using System;
using System.Collections.Generic;
using Landfall.Haste;
using UnityEngine;

namespace PerformanceIncrease
{
	internal static class Hooks
	{
		private const float OutOfSight = 1150f;

		public static void Install()
		{
			// Before the methods that call them: hooking a method compiles a copy of it.
			Try("dead parts", () =>
			{
				On.KeyPropHandler.DoSpawn += KeyProp;
				On.PropSpawner.SpawnProp += SpawnProp;
			});
			Try("level start", () => On.GM_Run.GenerateNewLevel += NewLevel);
			Try("music", () => On.Landfall.Haste.Music.MusicPlayer.SwitchSong += Sounds.SwitchSong);
			Try("mixer", () => On.LevelDeath.LerpReset += Sounds.CalmDown);
			Try("materials", () => On.ConfigMats.ProcessRenderer += EditMaterials);
			Try("far lasers", () => On.SpawnObject.DoSpawn += SpawnFar);
			Try("laser start", () => On.EnableRandom_Lasers.Go += PickLasers);
			Try("item icons", Icons.Install);
		}

		/// <summary>After an update of the game one of these may not fit any more. The others still do.</summary>
		private static void Try(string what, Action install)
		{
			try
			{
				install();
			}
			catch (Exception e)
			{
				Log.Warn($"{what}: left as in the game. {e.Message}");
			}
		}

		/// <summary>Everything a loading screen can hide.</summary>
		private static void NewLevel(On.GM_Run.orig_GenerateNewLevel orig, GM_Run self)
		{
			Sleep.Clear();
			Icons.Forget();
			if (Tuning.On)
				Prefabs.Prepare();
			orig(self);
			if (!Tuning.On)
				return;
			try
			{
				// Obstacles of a lobby should do the same thing at the same time for everybody.
				if (Settings.Sleep && !HasteNetworking.IsMultiplayer)
					Sleep.Begin(LevelGenerator.instance);
			}
			catch (Exception e)
			{
				Log.Error("not everything that is far away sleeps", e);
			}
			Sounds.Prepare();
			Garbage.Hold(true);
		}

		private static void KeyProp(On.KeyPropHandler.orig_DoSpawn orig, KeyPropHandler self, KeyPropSpawn spawn)
		{
			if (!Tuning.On)
			{
				orig(self, spawn);
				return;
			}
			GameObject prefab = spawn.objectToSpawn;
			spawn.objectToSpawn = Prefabs.Light(prefab);
			try
			{
				orig(self, spawn);
			}
			finally
			{
				// This can be one of the game's assets.
				spawn.objectToSpawn = prefab;
			}
		}

		private static void SpawnProp(On.PropSpawner.orig_SpawnProp orig, PropSpawner self, PropSpawnConfig config, PropSpawner.SpawnData data, System.Random random)
		{
			if (Tuning.On)
				data.objectToSpawn = Prefabs.Light(data.objectToSpawn);
			orig(self, config, data, random);
		}

		/// <summary>The game does this for every missile and every laser that appears, and compares names in capital letters each time.</summary>
		private static void EditMaterials(On.ConfigMats.orig_ProcessRenderer orig, ConfigMats self, Renderer renderer)
		{
			if (Tuning.On)
				BiomeEdits.Apply(self, renderer);
			else
				orig(self, renderer);
		}

		/// <summary>
		/// A stronghold makes 20 lasers a second for as long as it exists, wherever the player is: 80 of them
		/// at a time, each with two sounds, and looking for the ground in every frame. Nothing can be seen
		/// from this far away.
		/// </summary>
		private static void SpawnFar(On.SpawnObject.orig_DoSpawn orig, SpawnObject self)
		{
			if (Tuning.On && PlayerCharacter.localPlayer != null && self.TryGetComponent(out TimeEvent timer) && timer.repeating)
			{
				Vector3 way = self.transform.position - PlayerCharacter.localPlayer.transform.position;
				if (way.x * way.x + way.z * way.z > OutOfSight * OutOfSight)
					return;
			}
			orig(self);
		}

		/// <summary>
		/// This tries out some lasers and keeps those that hit the ground. It counts on the lasers having
		/// started before it, which isn't so for an obstacle that was asleep: then it fails, and all stay on.
		/// </summary>
		private static void PickLasers(On.EnableRandom_Lasers.orig_Go orig, EnableRandom_Lasers self)
		{
			var early = new List<(Transform beam, Vector3 scale)>();
			foreach (Laser laser in self.GetComponentsInChildren<Laser>())
			{
				if (laser.parts != null)
					continue;
				Transform beam = laser.transform.GetChild(0);
				early.Add((beam, beam.localScale));
				laser.Start();
			}
			orig(self);
			// They start once more by themselves, and take their width from this.
			foreach ((Transform beam, Vector3 scale) in early)
				beam.localScale = scale;
		}
	}
}
