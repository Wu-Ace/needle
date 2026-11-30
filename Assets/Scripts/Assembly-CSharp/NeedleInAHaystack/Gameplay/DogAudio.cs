using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogAudio
	{
		internal const string Folder = "Audio/Dog";

		internal const byte Bark = 0;

		internal const byte HappyBark = 1;

		internal const byte Yelp = 2;

		internal const byte Whine = 3;

		internal const byte Pant = 4;

		internal const int KindCount = 5;

		internal const float BarkVolume = 0.34f;

		internal const float HappyBarkVolume = 0.3f;

		internal const float YelpVolume = 0.38f;

		internal const float WhineVolume = 0.22f;

		internal const float PantVolume = 0.17f;

		internal const float VoiceMinimumDistance = 1.5f;

		internal const float VoiceMaximumDistance = 28f;

		internal const float MinimumWhineSeconds = 30f;

		internal const float MaximumWhineSeconds = 55f;

		internal const float LureBarkCooldownSeconds = 9f;

		private static readonly int[] played = new int[5];

		internal static AudioClip[] Barks => AuthoredClipSfx.Bank("Audio/Dog", "DogBark1", "DogBark2", "DogBark3");

		internal static AudioClip[] HappyBarks => AuthoredClipSfx.Bank("Audio/Dog", "DogHappy1", "DogHappy2", "DogHappy3");

		internal static AudioClip[] Yelps => AuthoredClipSfx.Bank("Audio/Dog", "DogYelp1", "DogYelp2", "DogYelp3");

		internal static AudioClip[] Whines => AuthoredClipSfx.Bank("Audio/Dog", "DogWhine1", "DogWhine2");

		internal static AudioClip[] Pants => AuthoredClipSfx.Bank("Audio/Dog", "DogPant1", "DogPant2");

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetPlayed()
		{
			Array.Clear(played, 0, played.Length);
		}

		internal static int PlayedCount(byte kind)
		{
			if (kind >= 5)
			{
				return 0;
			}
			return played[kind];
		}

		internal static void NotePlayed(byte kind)
		{
			if (kind < 5)
			{
				played[kind]++;
			}
		}

		internal static int VariantCount(byte kind)
		{
			return kind switch
			{
				3 => 2, 
				4 => 2, 
				_ => 3, 
			};
		}

		internal static float ResolveVolume(byte kind)
		{
			return kind switch
			{
				0 => 0.34f, 
				1 => 0.3f, 
				2 => 0.38f, 
				3 => 0.22f, 
				4 => 0.17f, 
				_ => 0f, 
			};
		}

		internal static AudioClip ResolveClip(byte kind, int variant)
		{
			AudioClip[] array = kind switch
			{
				0 => Barks, 
				1 => HappyBarks, 
				2 => Yelps, 
				3 => Whines, 
				4 => Pants, 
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
