using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Splines;

namespace PerformanceIncrease
{
	/// <summary>
	/// Obstacles, props and sparks the player isn't near yet are switched off. Otherwise everything in a
	/// level of eight kilometres moves, checks and shoots from the start, out of sight behind the haze.
	///
	/// They go to sleep in the frame in which the level was generated, before any of their scripts has
	/// started. Some obstacles are hundreds of objects. Switching one of those on takes long enough to be
	/// felt, so they come back in parts over several frames, and their scripts start with the last part.
	/// </summary>
	internal static class Sleep
	{
		// The haze is opaque at 1100 m, so everything wakes up out of sight.
		private const float WakeDistance = 1500f;
		private const float MustWakeDistance = 1150f;
		private const double WakeMs = 0.6;
		/// <summary>Objects with more parts than this wake in pieces of about this size.</summary>
		private const int PieceSize = 40;

		private sealed class Sleeper
		{
			public GameObject Object;
			public Vector3 Position;
			public float Radius;
			/// <summary>Only for large ones: what starts when all pieces are there.</summary>
			public List<Behaviour> Scripts;
			/// <summary>Switched off on their own, those further up first. Null for an object that wakes at once.</summary>
			public List<GameObject> Pieces;
			public int Awake;
		}

		private static readonly List<Sleeper> Sleepers = new List<Sleeper>();
		private static readonly List<Sleeper> Waking = new List<Sleeper>();
		private static readonly List<Renderer> FoundRenderers = new List<Renderer>();
		private static readonly List<Transform> FoundTransforms = new List<Transform>();
		private static Sleeper _opening;
		private static float _nextLook;

		/// <summary>The level was just generated, and everything in it stands where it belongs.</summary>
		public static void Begin(LevelGenerator level)
		{
			Clear();
			SpawnPoint spawn = level.GetComponentInChildren<SpawnPoint>();
			if (spawn == null)
				return;
			Vector3 player = spawn.transform.position;
			// Not GenObjects: conveyor belts are as long as the level.
			foreach (Transform group in new[] { level.keyProps.transform, level.propSpawner.transform, level.GetComponentInChildren<CoinSpawner>()?.transform.Find("Coins") })
			{
				if (group == null)
					continue;
				for (int i = 0; i < group.childCount; i++)
					Settle(group.GetChild(i).gameObject, player);
			}
		}

		private static void Settle(GameObject root, Vector3 player)
		{
			if (!root.activeSelf || !Measure(root, out Bounds bounds))
				return;
			// These belong to the ground, or throw their parts away when they are switched off.
			if (root.GetComponentInChildren<WorldModifier>(true) != null || root.GetComponentInChildren<SplineInstantiate>(true) != null)
				return;
			var sleeper = new Sleeper { Object = root, Position = bounds.center, Radius = bounds.extents.magnitude };
			if (Distance(sleeper, player) < WakeDistance)
				return;
			if (CountActive(root.transform) > PieceSize && !Whole(root.transform))
			{
				sleeper.Scripts = new List<Behaviour>();
				foreach (Behaviour script in root.GetComponentsInChildren<Behaviour>(true))
				{
					if (script == null || !script.enabled || !(script is MonoBehaviour || script is Animator || script is AudioSource || script is Light))
						continue;
					script.enabled = false;
					sleeper.Scripts.Add(script);
				}
				sleeper.Pieces = new List<GameObject>();
				Split(root.transform, sleeper.Pieces);
				foreach (GameObject piece in sleeper.Pieces)
					piece.SetActive(false);
			}
			root.SetActive(false);
			Sleepers.Add(sleeper);
		}

		/// <summary>False for something that can't be seen: it may be there for the whole level.</summary>
		private static bool Measure(GameObject root, out Bounds bounds)
		{
			bounds = default;
			bool any = false;
			root.GetComponentsInChildren(false, FoundRenderers);
			foreach (Renderer renderer in FoundRenderers)
			{
				if (renderer is ParticleSystemRenderer)
					continue;
				Bounds own = renderer.bounds;
				// Something that moves in itself is only sure of its size after it was drawn, but it knows where it stands.
				if (renderer is SkinnedMeshRenderer)
					own.center = renderer.transform.position;
				if (any)
					bounds.Encapsulate(own);
				else
					bounds = own;
				any = true;
			}
			FoundRenderers.Clear();
			return any;
		}

		private static int CountActive(Transform t)
		{
			t.GetComponentsInChildren(false, FoundTransforms);
			int count = FoundTransforms.Count;
			FoundTransforms.Clear();
			return count;
		}

		/// <summary>These look after everything below them, so that has to come along.</summary>
		private static bool Whole(Transform t)
		{
			return t.TryGetComponent(out Animator _) || t.TryGetComponent(out LODGroup _)
				|| t.TryGetComponent(out Rigidbody _) || t.TryGetComponent(out ParticleSystem _);
		}

		private static void Split(Transform t, List<GameObject> pieces)
		{
			for (int i = 0; i < t.childCount; i++)
			{
				Transform child = t.GetChild(i);
				if (!child.gameObject.activeSelf)
					continue;
				pieces.Add(child.gameObject);
				if (child.childCount > 0 && CountActive(child) > PieceSize && !Whole(child))
					Split(child, pieces);
			}
		}

		/// <summary>Wakes what the player is getting close to, a few objects per frame. Also after the setting was switched off.</summary>
		public static void Update()
		{
			if (Sleepers.Count == 0 && Waking.Count == 0 && _opening == null)
				return;
			PlayerCharacter character = PlayerCharacter.localPlayer;
			if (character == null)
				return;
			Vector3 player = character.transform.position;
			if (Time.unscaledTime >= _nextLook)
			{
				_nextLook = Time.unscaledTime + 0.2f;
				for (int i = Sleepers.Count - 1; i >= 0; i--)
				{
					if (Distance(Sleepers[i], player) >= WakeDistance)
						continue;
					Waking.Add(Sleepers[i]);
					Sleepers[i] = Sleepers[Sleepers.Count - 1];
					Sleepers.RemoveAt(Sleepers.Count - 1);
				}
			}
			if (Waking.Count == 0 && _opening == null)
				return;
			long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * WakeMs / 1000.0);
			if (_opening != null && Open(_opening, Distance(_opening, player) < MustWakeDistance ? long.MaxValue : until))
				_opening = null;
			int budget = 3 + Waking.Count / 60;
			for (int i = Waking.Count - 1; i >= 0; i--)
			{
				Sleeper sleeper = Waking[i];
				bool must = Distance(sleeper, player) < MustWakeDistance;
				if (!must && (budget <= 0 || Stopwatch.GetTimestamp() > until || sleeper.Pieces != null && _opening != null))
					continue;
				Waking.RemoveAt(i);
				if (!Open(sleeper, must ? long.MaxValue : until))
					_opening = sleeper;
				budget--;
			}
		}

		/// <summary>Switches an object on, piece by piece if it is a large one, until the time is up. True when it is complete.</summary>
		private static bool Open(Sleeper sleeper, long until)
		{
			if (sleeper.Object == null)
				return true;
			if (!sleeper.Object.activeSelf)
				sleeper.Object.SetActive(true);
			if (sleeper.Pieces == null)
				return true;
			while (sleeper.Awake < sleeper.Pieces.Count)
			{
				if (Stopwatch.GetTimestamp() > until)
					return false;
				GameObject piece = sleeper.Pieces[sleeper.Awake++];
				if (piece != null)
					piece.SetActive(true);
			}
			if (Stopwatch.GetTimestamp() > until)
				return false;
			foreach (Behaviour script in sleeper.Scripts)
			{
				if (script != null)
					script.enabled = true;
			}
			return true;
		}

		private static float Distance(Sleeper sleeper, Vector3 player)
		{
			float dx = sleeper.Position.x - player.x, dz = sleeper.Position.z - player.z;
			return Mathf.Sqrt(dx * dx + dz * dz) - sleeper.Radius;
		}

		public static void Clear()
		{
			Sleepers.Clear();
			Waking.Clear();
			_opening = null;
		}
	}
}
