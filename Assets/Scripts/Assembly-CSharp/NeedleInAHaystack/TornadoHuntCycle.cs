using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class TornadoHuntCycle
	{
		internal const float WarningDriftSeconds = 8f;

		internal const float TravelSpeedMultiplier = 0.85f;

		internal const float PlayerPursuit = 2f;

		internal const float MinimumPauseSeconds = 2.2f;

		private readonly uint seed;

		internal TornadoHuntPhase Phase { get; private set; } = TornadoHuntPhase.WarningDrift;

		internal float Elapsed { get; private set; }

		internal int Pass { get; private set; }

		internal bool IsPause
		{
			get
			{
				if (Phase != TornadoHuntPhase.PauseAfterApproach)
				{
					return Phase == TornadoHuntPhase.PauseBeforeApproach;
				}
				return true;
			}
		}

		internal float Speed => 0.85f * Phase switch
		{
			TornadoHuntPhase.WarningDrift => 2.5f, 
			TornadoHuntPhase.Approach => 6f * Mathf.Min(1.1f, 1.1f), 
			TornadoHuntPhase.Reposition => 5f, 
			_ => 0f, 
		};

		internal float Duration => Phase switch
		{
			TornadoHuntPhase.WarningDrift => 8f, 
			TornadoHuntPhase.Approach => (6f + Variation * 3f) * 2f, 
			TornadoHuntPhase.Reposition => (10f + Variation * 4f) / 2f, 
			TornadoHuntPhase.PauseAfterApproach => Mathf.Max(2.2f, (4f + Variation) / 2f), 
			_ => Mathf.Max(2.2f, (3f + Variation) / 2f), 
		};

		private float Variation => (float)((seed ^ (uint)(Pass * 747796405) ^ (uint)((int)Phase * -1403630843)) & 0xFF) / 255f;

		internal TornadoHuntCycle(uint seed)
		{
			this.seed = seed;
		}

		internal bool Step(float deltaTime, bool reachedDestination)
		{
			Elapsed += Mathf.Max(0f, deltaTime);
			if (Phase == TornadoHuntPhase.WarningDrift)
			{
				if (Elapsed < 8f)
				{
					return false;
				}
				Phase = TornadoHuntPhase.Approach;
				Elapsed = 0f;
				return true;
			}
			float num = ((Phase == TornadoHuntPhase.Approach) ? 4f : 2.5f);
			if (Elapsed < Duration && (IsPause || !reachedDestination || Elapsed < num))
			{
				return false;
			}
			Phase = (TornadoHuntPhase)((int)(Phase + 1) % 4);
			Elapsed = 0f;
			if (Phase == TornadoHuntPhase.Approach)
			{
				Pass++;
			}
			return true;
		}

		internal static float StepSpeed(float speed, float requested, float alignment, float deltaTime)
		{
			float num = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01((alignment + 0.15f) / 1.15f));
			float num2 = Mathf.Max(0f, requested) * num;
			return Mathf.MoveTowards(speed, num2, ((num2 < speed) ? 10f : 4.5f) * Mathf.Max(0f, deltaTime));
		}
	}
}
