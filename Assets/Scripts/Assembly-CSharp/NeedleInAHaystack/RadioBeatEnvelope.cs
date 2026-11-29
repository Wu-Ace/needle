using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RadioBeatEnvelope
	{
		[Serializable]
		private sealed class Track
		{
			public float samplesPerSecond;

			public float[] levels;
		}

		private static readonly Dictionary<string, Track> Tracks = new Dictionary<string, Track>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			Tracks.Clear();
		}

		public static bool TrySample(AudioSource source, out float level)
		{
			level = 0f;
			if (source == null || source.clip == null)
			{
				return false;
			}
			string name = source.clip.name;
			if (!Tracks.TryGetValue(name, out var value))
			{
				TextAsset textAsset = Resources.Load<TextAsset>("Audio/RadioBeatEnvelopes/" + name);
				value = ((textAsset != null) ? JsonUtility.FromJson<Track>(textAsset.text) : null);
				Tracks[name] = value;
			}
			if (value?.levels == null || value.levels.Length == 0 || value.samplesPerSecond <= 0f)
			{
				return false;
			}
			float num = Mathf.Clamp((float)source.timeSamples / (float)source.clip.frequency * value.samplesPerSecond, 0f, value.levels.Length - 1);
			int num2 = Mathf.FloorToInt(num);
			level = Mathf.Lerp(value.levels[num2], value.levels[Mathf.Min(num2 + 1, value.levels.Length - 1)], num - (float)num2);
			return true;
		}
	}
}
