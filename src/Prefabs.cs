using System.Collections.Generic;
using UnityEngine;

namespace PerformanceIncrease
{
	/// <summary>
	/// Obstacles without the parts that are switched off for good. A worker robot is 668 objects of which
	/// not one can be seen or touched, and a level gets up to a hundred robots.
	/// </summary>
	internal static class Prefabs
	{
		private static readonly Dictionary<GameObject, GameObject> Lighter = new Dictionary<GameObject, GameObject>();
		private static Transform _holder;

		private static Transform Holder
		{
			get
			{
				if (_holder == null)
				{
					// Under an inactive parent nothing wakes up.
					var holder = new GameObject("PerformanceIncrease.Prefabs");
					holder.SetActive(false);
					Object.DontDestroyOnLoad(holder);
					_holder = holder.transform;
				}
				return _holder;
			}
		}

		/// <summary>Before a level is generated.</summary>
		public static void Prepare()
		{
			// The last level's biome has put its colours on everything there was, and that includes these.
			foreach (Renderer renderer in Holder.GetComponentsInChildren<Renderer>(true))
				renderer.SetPropertyBlock(null);
		}

		/// <summary>The same prefab without its dead weight.</summary>
		public static GameObject Light(GameObject prefab)
		{
			if (prefab == null)
				return prefab;
			if (Lighter.TryGetValue(prefab, out GameObject light) && light != null)
				return light;
			// Something that isn't one of the game's assets belongs to another mod, which can do with it what it likes.
			if (prefab.scene.IsValid())
				return prefab;
			light = prefab;
			if (DeadParts(prefab).Count > 0)
			{
				light = Object.Instantiate(prefab, Holder);
				light.name = prefab.name;
				foreach (Transform part in DeadParts(light))
				{
					if (part != null)
						Object.DestroyImmediate(part.gameObject);
				}
			}
			Lighter[prefab] = light;
			return light;
		}

		/// <summary>
		/// Looked up in the game's files: nothing refers to these parts, and nothing above them switches
		/// its children on.
		/// </summary>
		private static List<Transform> DeadParts(GameObject root)
		{
			var found = new List<Transform>();
			// Five obstacles (excavator, laser spinner, both laser rings, barrage) still have a group from before
			// grunts got a spawner, with 6,000 to 20,000 objects in it.
			foreach (EnableRandom choice in root.GetComponentsInChildren<EnableRandom>(true))
			{
				if (choice.name == "Grunts" && !choice.gameObject.activeSelf && !choice.enableOnEnable && choice.transform != root.transform)
					found.Add(choice.transform);
			}
			// What a tool made of a model, and the model was used after all.
			foreach (LODGroup levels in root.GetComponentsInChildren<LODGroup>(true))
			{
				if (levels.name.Contains("_AutoLOD") && !levels.gameObject.activeSelf && levels.transform != root.transform
					&& levels.GetComponentInParent<Animator>(true) == null)
					found.Add(levels.transform);
			}
			if (root.name == "WorkerRobot")
			{
				foreach (Transform child in root.transform)
				{
					if (!child.gameObject.activeSelf && !found.Contains(child))
						found.Add(child);
				}
			}
			return found;
		}
	}
}
