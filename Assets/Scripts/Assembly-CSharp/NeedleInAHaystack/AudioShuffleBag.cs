using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class AudioShuffleBag
	{
		private AudioClip[] sourceBank;

		private AudioClip[] order = Array.Empty<AudioClip>();

		private int cursor;

		private AudioClip lastPlayed;

		private uint randomState;

		public AudioShuffleBag(uint seed)
		{
			randomState = ((seed != 0) ? seed : 2654435769u);
		}

		public AudioClip Next(AudioClip[] bank)
		{
			if (sourceBank != bank)
			{
				Rebuild(bank);
			}
			if (order.Length == 0)
			{
				return null;
			}
			if (cursor >= order.Length)
			{
				Shuffle();
			}
			return lastPlayed = order[cursor++];
		}

		private void Rebuild(AudioClip[] bank)
		{
			sourceBank = bank;
			int num = ((bank != null) ? Mathf.Min(bank.Length, 256) : 0);
			int num2 = 0;
			for (int i = 0; i < num; i++)
			{
				if (bank[i] != null)
				{
					num2++;
				}
			}
			order = ((num2 > 0) ? new AudioClip[num2] : Array.Empty<AudioClip>());
			int num3 = 0;
			for (int j = 0; j < num; j++)
			{
				if (bank[j] != null)
				{
					order[num3++] = bank[j];
				}
			}
			cursor = order.Length;
			Shuffle();
		}

		private void Shuffle()
		{
			for (int num = order.Length - 1; num > 0; num--)
			{
				int num2 = NextInt(num + 1);
				ref AudioClip reference = ref order[num];
				ref AudioClip reference2 = ref order[num2];
				AudioClip audioClip = order[num2];
				AudioClip audioClip2 = order[num];
				reference = audioClip;
				reference2 = audioClip2;
			}
			if (order.Length > 1 && order[0] == lastPlayed)
			{
				int num3 = 1 + NextInt(order.Length - 1);
				ref AudioClip reference = ref order[0];
				ref AudioClip reference3 = ref order[num3];
				AudioClip audioClip2 = order[num3];
				AudioClip audioClip = order[0];
				reference = audioClip2;
				reference3 = audioClip;
			}
			cursor = 0;
		}

		private int NextInt(int exclusiveMaximum)
		{
			randomState ^= randomState << 13;
			randomState ^= randomState >> 17;
			randomState ^= randomState << 5;
			if (exclusiveMaximum <= 1)
			{
				return 0;
			}
			return (int)(randomState % (uint)exclusiveMaximum);
		}
	}
}
