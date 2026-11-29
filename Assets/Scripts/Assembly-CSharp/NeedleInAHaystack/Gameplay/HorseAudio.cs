using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseAudio
	{
		internal const string Folder = "Audio/Horse";

		internal const byte Rustle = 0;

		internal const byte Snort = 1;

		internal const byte Neigh = 2;

		internal const byte Whinny = 3;

		internal const float NeighVolume = 0.5f;

		internal const float WhinnyVolume = 0.62f;

		internal const float SnortVolume = 0.42f;

		internal const float RustleVolume = 0.4f;

		internal const float HurtNeighVolume = 0.85f;

		internal const float WalkHoofVolume = 0.2f;

		internal const float GallopHoofVolume = 0.3f;

		internal const float VoiceMinimumDistance = 2f;

		internal const float VoiceMaximumDistance = 36f;

		internal const float HoofMinimumDistance = 1.2f;

		internal const float HoofMaximumDistance = 24f;

		internal const float MinimumIdleNeighSeconds = 45f;

		internal const float MaximumIdleNeighSeconds = 95f;

		internal const float SnortCooldownSeconds = 4f;

		internal const float VoiceGapSeconds = 2.5f;

		internal const float MinimumHoofGapSeconds = 0.03f;

		internal const float MountNeighCooldownSeconds = 20f;

		internal const float MountNeighChance = 0.5f;

		internal const float TamedWhinnyDelaySeconds = 0.55f;

		internal static AudioClip[] Neighs => AuthoredClipSfx.Bank("Audio/Horse", "HorseNeigh1", "HorseNeigh2");

		internal static AudioClip[] Whinnies => AuthoredClipSfx.Bank("Audio/Horse", "HorseWhinny");

		internal static AudioClip[] Snorts => AuthoredClipSfx.Bank("Audio/Horse", "HorseSnort1", "HorseSnort2", "HorseSnort3");

		internal static AudioClip[] HoofSteps => AuthoredClipSfx.Bank("Audio/Horse", "HorseHoofStep");

		internal static float ResolveIdleNeighDelay(double sample)
		{
			return Mathf.Lerp(45f, 95f, Mathf.Clamp01((float)sample));
		}

		internal static bool MayNeighWhileIdle(float speed, bool grazing)
		{
			if (!grazing)
			{
				if (float.IsFinite(speed))
				{
					return Mathf.Abs(speed) < 0.6f;
				}
				return false;
			}
			return true;
		}

		internal static bool IsDue(float now, float lastAt, float gap)
		{
			return now - lastAt >= gap;
		}

		internal static float ResolveHoofVolume(float speed)
		{
			return Mathf.Lerp(0.2f, 0.3f, Mathf.InverseLerp(1f, 9.5f, Mathf.Abs(speed)));
		}

		internal static float ResolveHoofPitch(float sample)
		{
			return Mathf.Lerp(0.92f, 1.08f, Mathf.Clamp01(sample));
		}

		internal static float ResolveVoiceVolume(byte kind)
		{
			return kind switch
			{
				3 => 0.62f, 
				2 => 0.5f, 
				1 => 0.42f, 
				_ => 0f, 
			};
		}

		internal static AudioClip ResolveClip(byte kind, int variant)
		{
			AudioClip[] array = kind switch
			{
				3 => Whinnies, 
				2 => Neighs, 
				1 => Snorts, 
				_ => null, 
			};
			if (array == null || array.Length == 0)
			{
				return null;
			}
			if (variant < 0 || variant >= array.Length)
			{
				return AuthoredClipSfx.Pick(array);
			}
			return array[variant];
		}
	}
}
