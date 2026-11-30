using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(AudioSource))]
	public sealed class MenuMusicPlayer : MonoBehaviour
	{
		public const float MinimumTrackSecondsBeforeAdvance = 0.5f;

		[SerializeField]
		private AudioClip musicClip;

		[Tooltip("Songs played in order after the first track. Authored from the crew radio's playlist so the menu and the in-game radio share one track list.")]
		[SerializeField]
		private AudioClip[] playlist = Array.Empty<AudioClip>();

		[SerializeField]
		[Range(0f, 1f)]
		private float authoredVolume = 0.55f;

		[SerializeField]
		[Min(0.05f)]
		private float fadeInSeconds = 0.65f;

		[Tooltip("How long before the current song ends the next song's audio data is requested.")]
		[SerializeField]
		[Min(0f)]
		private float preloadLeadSeconds = 8f;

		private AudioSource source;

		private AudioClip[] playOrder = Array.Empty<AudioClip>();

		private int currentIndex;

		private float trackStartedAt;

		private bool playbackRequested;

		private bool nextPreloaded;

		public AudioClip MusicClip => musicClip;

		public IReadOnlyList<AudioClip> Playlist => playlist ?? Array.Empty<AudioClip>();

		public float AuthoredVolume => authoredVolume;

		public float FadeInSeconds => fadeInSeconds;

		public void Configure(AudioClip clip, float volume = 0.55f, float fadeSeconds = 0.65f)
		{
			musicClip = clip;
			authoredVolume = Mathf.Clamp01(volume);
			fadeInSeconds = Mathf.Max(0.05f, fadeSeconds);
			ConfigureSource();
		}

		public void ConfigurePlaylist(AudioClip[] tracks)
		{
			playlist = ((tracks != null) ? ((AudioClip[])tracks.Clone()) : Array.Empty<AudioClip>());
			ConfigureSource();
		}

		public static AudioClip[] BuildPlayOrder(AudioClip firstTrack, IReadOnlyList<AudioClip> tracks, out int startIndex)
		{
			List<AudioClip> list = new List<AudioClip>((tracks?.Count ?? 0) + 1);
			if (tracks != null)
			{
				for (int i = 0; i < tracks.Count; i++)
				{
					if (tracks[i] != null)
					{
						list.Add(tracks[i]);
					}
				}
			}
			startIndex = 0;
			if (firstTrack != null)
			{
				int num = list.IndexOf(firstTrack);
				if (num >= 0)
				{
					startIndex = num;
				}
				else
				{
					list.Insert(0, firstTrack);
				}
			}
			return list.ToArray();
		}

		public static int ResolveNextTrackIndex(int currentIndex, int trackCount)
		{
			if (trackCount <= 0)
			{
				return 0;
			}
			if (currentIndex < 0 || currentIndex >= trackCount)
			{
				return 0;
			}
			return (currentIndex + 1) % trackCount;
		}

		public static bool ShouldPreloadNextTrack(float remainingSeconds, float leadSeconds, int trackCount)
		{
			if (trackCount > 1)
			{
				return remainingSeconds <= Mathf.Max(0f, leadSeconds);
			}
			return false;
		}

		public static bool ShouldAdvanceTrack(bool isPlaying, bool audioPaused, float secondsSinceTrackStarted, int trackCount)
		{
			if (trackCount > 1 && !isPlaying && !audioPaused)
			{
				return secondsSinceTrackStarted >= 0.5f;
			}
			return false;
		}

		private void Awake()
		{
			ConfigureSource();
		}

		private void OnEnable()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			ConfigureSource();
			if (!(source == null))
			{
				if (playlist == null || playlist.Length == 0)
				{
					playlist = FindRadioPlaylist();
					ConfigureSource();
				}
				var editedTrack = global::RecoveryAudio.MenuTrack();
				int startIndex;
				if (editedTrack)
				{
					playOrder = new[] { editedTrack };
					Debug.Log($"[LiveAudio] Menu track: {editedTrack.name}");
					source.loop = true;
					startIndex = 0;
				}
				else
				{
					playOrder = BuildPlayOrder(musicClip, playlist, out startIndex);
				}
				if (playOrder.Length != 0)
				{
					source.volume = 0f;
					playbackRequested = true;
					PlayTrack(startIndex);
				}
			}
		}

		private void Update()
		{
			if (source == null || !playbackRequested)
			{
				return;
			}
			if (!source.isPlaying)
			{
				bool audioPaused = (AudioListener.pause && !source.ignoreListenerPause) || (!Application.isFocused && !Application.runInBackground);
				if (ShouldAdvanceTrack(isPlaying: false, audioPaused, Time.unscaledTime - trackStartedAt, playOrder.Length))
				{
					PlayTrack(ResolveNextTrackIndex(currentIndex, playOrder.Length));
				}
			}
			else
			{
				float target = MusicVolumePlayback.ResolveSourceVolume(authoredVolume);
				float num = Mathf.Max(0.01f, authoredVolume) / Mathf.Max(0.05f, fadeInSeconds);
				source.volume = Mathf.MoveTowards(source.volume, target, num * Time.unscaledDeltaTime);
				PreloadNextTrackIfDue();
			}
		}

		private void OnDisable()
		{
			playbackRequested = false;
			if (source != null && source.isPlaying)
			{
				source.Stop();
			}
		}

		private void OnValidate()
		{
			authoredVolume = Mathf.Clamp01(authoredVolume);
			fadeInSeconds = Mathf.Max(0.05f, fadeInSeconds);
			preloadLeadSeconds = Mathf.Max(0f, preloadLeadSeconds);
			ConfigureSource();
		}

		private void PlayTrack(int index)
		{
			if (playOrder.Length != 0)
			{
				currentIndex = Mathf.Clamp(index, 0, playOrder.Length - 1);
				AudioClip audioClip = playOrder[currentIndex];
				AudioClip clip = source.clip;
				if (source.isPlaying)
				{
					source.Stop();
				}
				if (audioClip.loadState == AudioDataLoadState.Unloaded)
				{
					audioClip.LoadAudioData();
				}
				source.clip = global::RecoveryAudio.Resolve(audioClip);
				source.Play();
				trackStartedAt = Time.unscaledTime;
				nextPreloaded = false;
				if (clip != null && clip != audioClip && clip != playOrder[ResolveNextTrackIndex(currentIndex, playOrder.Length)])
				{
					clip.UnloadAudioData();
				}
			}
		}

		private void PreloadNextTrackIfDue()
		{
			if (nextPreloaded || playOrder.Length <= 1)
			{
				return;
			}
			AudioClip clip = source.clip;
			if (!(clip == null) && clip.frequency > 0 && ShouldPreloadNextTrack((float)(clip.samples - source.timeSamples) / (float)clip.frequency, preloadLeadSeconds, playOrder.Length))
			{
				AudioClip audioClip = playOrder[ResolveNextTrackIndex(currentIndex, playOrder.Length)];
				if (audioClip != null && audioClip.loadState == AudioDataLoadState.Unloaded)
				{
					audioClip.LoadAudioData();
				}
				nextPreloaded = true;
			}
		}

		private void ConfigureSource()
		{
			if ((object)source == null)
			{
				source = GetComponent<AudioSource>();
			}
			if (!(source == null))
			{
				source.playOnAwake = false;
				source.loop = CountPlayableTracks() <= 1;
				source.spatialBlend = 0f;
				source.spatialize = false;
				source.spatializePostEffects = false;
				source.dopplerLevel = 0f;
				source.panStereo = 0f;
				source.ignoreListenerPause = true;
				if (!playbackRequested)
				{
					source.clip = global::RecoveryAudio.Resolve(musicClip);
				}
			}
		}

		private static AudioClip[] FindRadioPlaylist()
		{
			IReadOnlyList<NetworkPrefab> readOnlyList = ((!(NetworkManager.Singleton != null)) ? null : NetworkManager.Singleton.NetworkConfig?.Prefabs?.Prefabs);
			if (readOnlyList != null)
			{
				foreach (NetworkPrefab item in readOnlyList)
				{
					if (item?.Prefab != null && item.Prefab.TryGetComponent<RadioItem>(out var component))
					{
						AudioClip[] authoredTracks = component.AuthoredTracks;
						if (authoredTracks != null && authoredTracks.Length > 0)
						{
							return (AudioClip[])authoredTracks.Clone();
						}
					}
				}
			}
			return Array.Empty<AudioClip>();
		}

		private int CountPlayableTracks()
		{
			int startIndex;
			return BuildPlayOrder(musicClip, playlist, out startIndex).Length;
		}
	}
}
