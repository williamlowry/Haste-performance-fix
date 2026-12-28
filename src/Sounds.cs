using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Landfall.Haste.Music;
using UnityEngine;
using UnityEngine.Audio;
using Zorro.Core;

namespace PerformanceIncrease
{
	/// <summary>
	/// What can be done about the hitches that come from sound.
	///
	/// The game's sound effects are unpacked when they are played for the first time, on the main thread:
	/// 15 ms for a longer one, and there are 800.
	/// </summary>
	internal static class Sounds
	{
		private const double SecondsFirstTime = 2.5;
		private const double SecondsPerLevel = 0.4;

		private static readonly List<AudioClip> Waiting = new List<AudioClip>();
		/// <summary>Everything ever seen. Unity throws out what nothing refers to when it loads a scene, so this also keeps the sounds unpacked.</summary>
		private static readonly HashSet<AudioClip> Known = new HashSet<AudioClip>();
		private static bool _first = true;
		private static AudioSource _hum;
		private static AudioClip _tone;
		private static int _importance = -1;

		/// <summary>Behind the loading screen of a level.</summary>
		public static void Prepare()
		{
			try
			{
				Collect();
				Unpack(_first ? SecondsFirstTime : SecondsPerLevel);
				_first = false;
			}
			catch (Exception e)
			{
				Log.Warn("sounds are unpacked when they are played: " + e.Message);
			}
		}

		private static void Collect()
		{
			// Loops first: every obstacle has some. Then the effects, short ones first, because those are
			// heard the most. What the character says comes after that. The other characters stay out of
			// it: they don't talk in a level.

			void Add(IEnumerable<AudioClip> clips)
			{
				foreach (AudioClip clip in clips.Where(c => c != null && c.loadType == AudioClipLoadType.DecompressOnLoad).OrderBy(c => c.length))
				{
					if (Known.Add(clip) && clip.loadState == AudioDataLoadState.Unloaded)
						Waiting.Add(clip);
				}
			}

			Add(Resources.FindObjectsOfTypeAll<AudioSource>().Where(s => !s.gameObject.scene.IsValid()).Select(s => s.clip));
			HashSet<SFX_Instance> talk = Of(Resources.FindObjectsOfTypeAll<InteractionVocalBank>());
			HashSet<SFX_Instance> voice = Of(Resources.FindObjectsOfTypeAll<VocalBank>());
			SFX_Instance[] all = Resources.FindObjectsOfTypeAll<SFX_Instance>();
			Add(all.Where(s => !talk.Contains(s) && !voice.Contains(s)).SelectMany(s => s.clips ?? Array.Empty<AudioClip>()));
			Add(voice.Where(s => !talk.Contains(s)).SelectMany(s => s.clips ?? Array.Empty<AudioClip>()));
		}

		/// <summary>The sounds that some assets of the game refer to.</summary>
		private static HashSet<SFX_Instance> Of(IEnumerable<UnityEngine.Object> banks)
		{
			var found = new HashSet<SFX_Instance>();
			foreach (UnityEngine.Object bank in banks)
				Search(bank, found, 0);
			return found;
		}

		private static void Search(object holder, HashSet<SFX_Instance> found, int depth)
		{
			foreach (FieldInfo field in holder.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
			{
				object value = field.GetValue(holder);
				if (value is SFX_Instance one)
				{
					if (one != null)
						found.Add(one);
				}
				else if (value is IEnumerable many && !(value is string))
				{
					foreach (object item in many)
					{
						if (item is SFX_Instance each)
						{
							if (each != null)
								found.Add(each);
						}
						else if (item != null && !(item is UnityEngine.Object) && depth < 2 && item.GetType().Assembly == typeof(SFX_Instance).Assembly)
						{
							Search(item, found, depth + 1);
						}
					}
				}
			}
		}

		private static void Unpack(double seconds)
		{
			if (Waiting.Count == 0)
				return;
			long until = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency);
			int done = 0;
			while (done < Waiting.Count && Stopwatch.GetTimestamp() < until)
			{
				AudioClip clip = Waiting[done++];
				if (clip == null || clip.loadState != AudioDataLoadState.Unloaded)
					continue;
				clip.LoadAudioData();
			}
			Waiting.RemoveRange(0, done);
		}

		/// <summary>During a run, and not when this mod is off.</summary>
		public static void Care(bool care)
		{
			try
			{
				// True Endless does the same with the music: when it takes over there is nothing to undo.
				if (care || !Tuning.TrueEndlessRuns)
					KeepMusic(care);
				KeepMixerAwake(care);
			}
			catch (Exception e)
			{
				Log.Warn("the sounds stay as the game has them: " + e.Message);
			}
		}

		// ---- the mixer -------------------------------------------------------------------

		/// <summary>
		/// Unity puts a sound mixer to sleep when nothing can be heard on it, and wakes it with the next sound.
		/// A tone at 25 Hz and -54 dB, far below what anybody can hear, keeps it from doing that all the time.
		/// </summary>
		private static void KeepMixerAwake(bool awake)
		{
			if (!awake)
			{
				if (_hum != null)
					UnityEngine.Object.Destroy(_hum.gameObject);
				_hum = null;
				return;
			}
			if (_hum != null)
				return;
			AudioMixerGroup master = SingletonAsset<StaticReferences>.Instance.masterMixerGroup;
			if (master == null)
				return;
			if (_tone == null)
			{
				const int rate = 24000, cycles = 25;
				var wave = new float[rate];
				for (int i = 0; i < wave.Length; i++)
					wave[i] = 0.002f * Mathf.Sin(2f * Mathf.PI * cycles * i / rate);
				_tone = AudioClip.Create("PerformanceIncrease.Hum", wave.Length, 1, rate, false);
				_tone.SetData(wave, 0);
			}
			var go = new GameObject("PerformanceIncrease.Hum") { hideFlags = HideFlags.HideAndDontSave };
			UnityEngine.Object.DontDestroyOnLoad(go);
			_hum = go.AddComponent<AudioSource>();
			_hum.playOnAwake = false;
			_hum.clip = _tone;
			_hum.loop = true;
			_hum.spatialBlend = 0f;
			_hum.priority = 0;
			_hum.ignoreListenerPause = true;
			_hum.bypassReverbZones = true;
			_hum.outputAudioMixerGroup = master;
			_hum.Play();
		}

		private const float CalmAfter = 4f;
		private static float _calmSince;
		private static int _calmFrame;
		private static bool _calm;

		/// <summary>
		/// LevelDeath.LerpReset. While the collapse behind the player is far away the game turns its effects down:
		/// four settings of the mixer and three loops, a little further in every frame, for as long as a level
		/// lasts. After a few seconds there is nothing left to turn down.
		/// </summary>
		public static void CalmDown(On.LevelDeath.orig_LerpReset orig, LevelDeath self)
		{
			if (_calmFrame != Time.frameCount - 1)
			{
				_calmSince = Time.time;
				_calm = false;
			}
			_calmFrame = Time.frameCount;
			if (!Tuning.On || Time.time - _calmSince < CalmAfter)
			{
				orig(self);
				return;
			}
			if (_calm)
				return;
			_calm = true;
			orig(self);
			foreach (AudioSource loop in new[] { self.crackLvl1, self.crackLvl2, self.humming })
			{
				if (loop != null)
					loop.volume = 0f;
			}
			if (PostHandler.instance != null)
				PostHandler.instance.leveldeathAmount = 0f;
		}

		// ---- music -----------------------------------------------------------------------

		/// <summary>
		/// MusicPlayer.SwitchSong. After the new song was faded in, the game starts it a second time on its
		/// other source and winds it forward to the same place, which stops everything for 30 to 40 ms.
		/// The two sources are the same in every other way, so here they swap their places.
		/// </summary>
		public static IEnumerator SwitchSong(On.Landfall.Haste.Music.MusicPlayer.orig_SwitchSong orig, MusicPlayer self,
			AudioClip newClip, float fadeTime, float startTime, MusicPlaylist newPlaylist, SFX_Instance sfx)
		{
			return !Tuning.On
				? orig(self, newClip, fadeTime, startTime, newPlaylist, sfx)
				: Switch(self, newClip, fadeTime, startTime);
		}

		private static IEnumerator Switch(MusicPlayer self, AudioClip newClip, float fadeTime, float startTime)
		{
			while (self.isFadingOut)
				yield return null;
			if (self.nextToPlay == null)
				yield break;
			if (!self.m_AudioSourceCurrent.isPlaying)
				self.m_AudioSourceCurrent.Play();
			self.isSwitchingMusic = true;
			MusicPlaylist.MusicPlaylistTrack track = self.nextToPlay.playlist.tracks[self.currentTrackId];
			if (track.TransitionClips != null && track.TransitionClips.Length != 0)
			{
				float delay = MusicTransition.instance.PlayTransition(track, MusicPlaylist.TransitionClip.TransitionTriggerTiming.Start) - track.musicTail;
				float waited = 0f;
				while (delay > 0f && waited < 0.99f)
				{
					if (waited < track.previousTrackFadeOutTime)
						self.m_AudioSourceCurrent.volume = Mathf.Lerp(1f, 0f, waited / track.previousTrackFadeOutTime);
					else if (track.previousTrackFadeOutTime == 0f)
						self.m_AudioSourceCurrent.volume = 0f;
					waited += Step(delay);
					yield return null;
				}
			}
			self.m_AudioSourceNext.clip = newClip;
			self.m_AudioSourceNext.volume = 0f;
			self.m_AudioSourceNext.time = startTime;
			self.m_AudioSourceNext.Play();
			float volume = self.m_AudioSourceCurrent.volume;
			float passed = 0f;
			while (fadeTime > 0f && passed < 1f)
			{
				self.m_AudioSourceNext.volume = Mathf.Lerp(0f, 1f, passed);
				self.m_AudioSourceCurrent.volume = Mathf.Lerp(volume, 0f, passed);
				passed += Step(fadeTime);
				yield return null;
			}
			self.EndOfFade(self.nextToPlay.playlist.tracks[self.currentTrackId]);
			AudioSource old = self.m_AudioSourceCurrent, current = self.m_AudioSourceNext;
			if (self.currentlyPlaying != null && old.clip != null)
				self.currentlyPlaying.lastPlayedTimeStamp = old.time;
			self.nextToPlay.lastPlayedId = self.currentTrackId;
			current.volume = 1f;
			current.loop = old.loop;
			self.m_AudioSourceCurrent = current;
			self.m_AudioSourceNext = old;
			old.Stop();
			old.clip = null;
			old.loop = true;
			self.currentlyPlaying = self.nextToPlay;
			self.nextToPlay = null;
			self.isSwitchingMusic = false;
			if (self.clearRandom)
			{
				self.clearRandom = false;
				self.ClearRandom();
			}
			yield return null;
		}

		private static float Step(float duration) => Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.02f) / duration;

		/// <summary>
		/// The game plays up to 100 sounds at a time and drops the least important ones. All of its sounds are equally
		/// important, the music included, and music is the one thing that can't just be picked up again.
		/// </summary>
		private static void KeepMusic(bool keep)
		{
			MusicPlayer music = MusicPlayer.Instance;
			if (music == null)
				return;
			if (keep && _importance < 0 && music.m_AudioSourceCurrent != null)
				_importance = music.m_AudioSourceCurrent.priority;
			if (_importance < 0)
				return;
			foreach (AudioSource source in new[] { music.m_AudioSourceCurrent, music.m_AudioSourceNext })
			{
				if (source != null)
					source.priority = keep ? 0 : _importance;
			}
			if (!keep)
				_importance = -1;
		}
	}
}
