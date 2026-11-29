using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class AuthoredClipSfx
	{
		private static readonly Dictionary<string, AudioClip[]> banks = new Dictionary<string, AudioClip[]>();

		private static readonly Dictionary<AudioClip[], int> lastPicked = new Dictionary<AudioClip[], int>();

		private static AudioSource localSource;

		private static GameplaySfxLibrary library;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			banks.Clear();
			lastPicked.Clear();
			localSource = null;
			library = null;
		}

		internal static AudioClip[] Bank(string folder, params string[] names)
		{
			string key = folder + "|" + string.Join("|", names);
			if (banks.TryGetValue(key, out var value))
			{
				return value;
			}
			List<AudioClip> list = new List<AudioClip>(names.Length);
			foreach (string text in names)
			{
				AudioClip audioClip = Resources.Load<AudioClip>(folder + "/" + text);
				if (audioClip != null)
				{
					list.Add(audioClip);
				}
			}
			value = list.ToArray();
			banks[key] = value;
			return value;
		}

		internal static AudioClip Pick(AudioClip[] bank)
		{
			if (bank == null || bank.Length == 0)
			{
				return null;
			}
			if (bank.Length == 1)
			{
				return bank[0];
			}
			lastPicked.TryGetValue(bank, out var value);
			int num = Random.Range(0, bank.Length - 1);
			if (num >= value)
			{
				num++;
			}
			lastPicked[bank] = num;
			return bank[num];
		}

		internal static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch = 1f, float minimumDistance = 1.5f, float maximumDistance = 30f)
		{
			Spawn(clip, null, position, volume, pitch, minimumDistance, maximumDistance);
		}

		internal static void PlayAttached(AudioClip clip, Transform owner, float volume, float pitch = 1f, float minimumDistance = 1.5f, float maximumDistance = 30f)
		{
			if (!(owner == null))
			{
				Spawn(clip, owner, owner.position, volume, pitch, minimumDistance, maximumDistance);
			}
		}

		internal static void PlayLocal(AudioClip clip, float volume)
		{
			if (Application.isPlaying && !(clip == null))
			{
				if (localSource == null)
				{
					GameObject gameObject = new GameObject("Authored local audio");
					Object.DontDestroyOnLoad(gameObject);
					localSource = gameObject.AddComponent<AudioSource>();
					localSource.playOnAwake = false;
					localSource.spatialBlend = 0f;
					localSource.outputAudioMixerGroup = Library()?.UiOutput;
				}
				GameplaySfxPlayback.PlayOneShot(localSource, clip, volume);
			}
		}

		private static void Spawn(AudioClip clip, Transform owner, Vector3 position, float volume, float pitch, float minimumDistance, float maximumDistance)
		{
			if (Application.isPlaying && !(clip == null))
			{
				GameObject gameObject = new GameObject("Authored one-shot");
				if (owner != null)
				{
					gameObject.transform.SetParent(owner, worldPositionStays: false);
				}
				gameObject.transform.position = position;
				AudioSource audioSource = gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialSource(audioSource, minimumDistance, maximumDistance);
				audioSource.outputAudioMixerGroup = Library()?.WorldOutput;
				audioSource.pitch = Mathf.Max(0.05f, pitch);
				GameplaySfxPlayback.PlayOneShot(audioSource, clip, volume);
				Object.Destroy(gameObject, clip.length / audioSource.pitch + 0.1f);
			}
		}

		private static GameplaySfxLibrary Library()
		{
			if (!(library != null))
			{
				return library = GameplaySfxLibrary.ResolveActiveLibrary();
			}
			return library;
		}
	}
}
