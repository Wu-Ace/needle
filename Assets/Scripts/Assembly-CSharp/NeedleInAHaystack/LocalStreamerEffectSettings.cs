using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalStreamerEffectSettings
	{
		public const int MinimumHay = 100;

		public const int MaximumHay = 100000000;

		public const int MinimumMoney = 1;

		public const int MaximumMoney = 1000000;

		public const float MinimumEffectSeconds = 5f;

		public const float MaximumEffectSeconds = 120f;

		public const float MinimumSlowSpeed = 0.1f;

		public const float MaximumSlowSpeed = 0.9f;

		public const float MinimumFastSpeed = 1.1f;

		public const float MaximumFastSpeed = 3f;

		public const float MinimumLockSeconds = 10f;

		public const float MaximumLockSeconds = 600f;

		public const float MinimumPressSpacing = 0.1f;

		public const float MaximumPressSpacing = 2f;

		public const int MinimumQueue = 1;

		public const int MaximumQueue = 100;

		public const float MinimumAlertSeconds = 1f;

		public const float MaximumAlertSeconds = 10f;

		public const float MinimumResetDelay = 0f;

		public const float MaximumResetDelay = 120f;

		public const int MinimumSaves = 1;

		public const int MaximumSaves = 100;

		public int hayAdded;

		public int hayRemoved;

		public int moneyGiven;

		public int moneyTaken;

		public float slowSeconds = 20f;

		public float slowSpeed = 0.5f;

		public float speedSeconds = 20f;

		public float fastSpeed = 1.6f;

		public float noUpgradesSeconds = 60f;

		public float needleRainSeconds = 25f;

		public float pressSpacingSeconds = 0.35f;

		public int queueLimit = 24;

		public float alertSeconds = 3.2f;

		public float resetDelaySeconds = 10f;

		public bool countdowns = true;

		public int savesToStopReset = 1;

		public float moonJumpSeconds = 20f;

		public float nightSeconds = 45f;

		[NonSerialized]
		public int pressSaves = 1;

		private static readonly LocalStreamerEffectSettings Fallback = new LocalStreamerEffectSettings();

		public float ResetCountdownSeconds
		{
			get
			{
				if (!countdowns)
				{
					return 0f;
				}
				return resetDelaySeconds;
			}
		}

		public static LocalStreamerEffectSettings Host
		{
			get
			{
				if (LocalPauseSettingsService.Instance != null)
				{
					LocalStreamerEffectSettings localStreamerEffectSettings = LocalPauseSettingsService.Instance.EffectiveSettings?.streamerEffects;
					if (localStreamerEffectSettings != null)
					{
						return localStreamerEffectSettings;
					}
				}
				return Fallback;
			}
		}

		public static LocalStreamerEffectSettings CreateDefaults()
		{
			return new LocalStreamerEffectSettings();
		}

		public LocalStreamerEffectSettings Clone()
		{
			return (LocalStreamerEffectSettings)MemberwiseClone();
		}

		public void Normalize()
		{
			hayAdded = Amount(hayAdded, 100, 100000000);
			hayRemoved = Amount(hayRemoved, 100, 100000000);
			moneyGiven = Amount(moneyGiven, 1, 1000000);
			moneyTaken = Amount(moneyTaken, 1, 1000000);
			slowSeconds = Clamp(slowSeconds, 5f, 120f, 20f);
			slowSpeed = Clamp(slowSpeed, 0.1f, 0.9f, 0.5f);
			speedSeconds = Clamp(speedSeconds, 5f, 120f, 20f);
			fastSpeed = Clamp(fastSpeed, 1.1f, 3f, 1.6f);
			noUpgradesSeconds = Clamp(noUpgradesSeconds, 10f, 600f, 60f);
			needleRainSeconds = Clamp(needleRainSeconds, 5f, 120f, 25f);
			pressSpacingSeconds = Clamp(pressSpacingSeconds, 0.1f, 2f, 0.35f);
			queueLimit = ((queueLimit <= 0) ? 24 : Math.Clamp(queueLimit, 1, 100));
			alertSeconds = Clamp(alertSeconds, 1f, 10f, 3.2f);
			resetDelaySeconds = ((float.IsNaN(resetDelaySeconds) || float.IsInfinity(resetDelaySeconds) || resetDelaySeconds < 0f) ? 10f : Math.Clamp((float)Math.Round(resetDelaySeconds), 0f, 120f));
			savesToStopReset = Math.Clamp((savesToStopReset <= 0) ? 1 : savesToStopReset, 1, 100);
			moonJumpSeconds = Clamp(moonJumpSeconds, 5f, 120f, 20f);
			nightSeconds = Clamp(nightSeconds, 5f, 120f, 45f);
			pressSaves = Math.Clamp((pressSaves <= 0) ? 1 : pressSaves, 1, 100);
		}

		public static bool HasAmount(StreamerEffect effect)
		{
			if (effect != StreamerEffect.AddHay && effect != StreamerEffect.RemoveHay && effect != StreamerEffect.AddMoney && effect != StreamerEffect.RemoveMoney && effect != StreamerEffect.SlowMovement && effect != StreamerEffect.SpeedBoost && effect != StreamerEffect.NoUpgrades && effect != StreamerEffect.NeedleRain && effect != StreamerEffect.ResetHaystack && effect != StreamerEffect.SaveHaystack && effect != StreamerEffect.MoonJump)
			{
				return effect == StreamerEffect.Nightfall;
			}
			return true;
		}

		public int AmountOf(StreamerEffect effect)
		{
			return effect switch
			{
				StreamerEffect.AddHay => hayAdded, 
				StreamerEffect.RemoveHay => hayRemoved, 
				StreamerEffect.AddMoney => moneyGiven, 
				StreamerEffect.RemoveMoney => moneyTaken, 
				StreamerEffect.SlowMovement => (int)Math.Round(slowSeconds), 
				StreamerEffect.SpeedBoost => (int)Math.Round(speedSeconds), 
				StreamerEffect.NoUpgrades => (int)Math.Round(noUpgradesSeconds), 
				StreamerEffect.NeedleRain => (int)Math.Round(needleRainSeconds), 
				StreamerEffect.ResetHaystack => (int)Math.Round(resetDelaySeconds), 
				StreamerEffect.SaveHaystack => 1, 
				StreamerEffect.MoonJump => (int)Math.Round(moonJumpSeconds), 
				StreamerEffect.Nightfall => (int)Math.Round(nightSeconds), 
				_ => 0, 
			};
		}

		public LocalStreamerEffectSettings WithAmount(StreamerEffect effect, int amount)
		{
			if (!HasAmount(effect))
			{
				return this;
			}
			LocalStreamerEffectSettings localStreamerEffectSettings = Clone();
			amount = Math.Max(0, amount);
			switch (effect)
			{
			case StreamerEffect.AddHay:
				localStreamerEffectSettings.hayAdded = amount;
				break;
			case StreamerEffect.RemoveHay:
				localStreamerEffectSettings.hayRemoved = amount;
				break;
			case StreamerEffect.AddMoney:
				localStreamerEffectSettings.moneyGiven = amount;
				break;
			case StreamerEffect.RemoveMoney:
				localStreamerEffectSettings.moneyTaken = amount;
				break;
			case StreamerEffect.SlowMovement:
				localStreamerEffectSettings.slowSeconds = amount;
				break;
			case StreamerEffect.SpeedBoost:
				localStreamerEffectSettings.speedSeconds = amount;
				break;
			case StreamerEffect.NoUpgrades:
				localStreamerEffectSettings.noUpgradesSeconds = amount;
				break;
			case StreamerEffect.NeedleRain:
				localStreamerEffectSettings.needleRainSeconds = amount;
				break;
			case StreamerEffect.ResetHaystack:
				localStreamerEffectSettings.resetDelaySeconds = amount;
				break;
			case StreamerEffect.SaveHaystack:
				localStreamerEffectSettings.pressSaves = amount;
				break;
			case StreamerEffect.MoonJump:
				localStreamerEffectSettings.moonJumpSeconds = amount;
				break;
			case StreamerEffect.Nightfall:
				localStreamerEffectSettings.nightSeconds = amount;
				break;
			}
			localStreamerEffectSettings.Normalize();
			return localStreamerEffectSettings;
		}

		public int HayPerPress(bool add, long totalHayPieces)
		{
			int num = (add ? hayAdded : hayRemoved);
			if (num <= 0)
			{
				return StreamerEffects.HayAmount(totalHayPieces);
			}
			return Math.Clamp(num, 100, 100000000);
		}

		public int MoneyPerPress(bool give, double creditsPerMinute)
		{
			int num = (give ? moneyGiven : moneyTaken);
			if (num <= 0)
			{
				return StreamerEffects.MoneyAmount(creditsPerMinute);
			}
			return (int)Math.Min(536870911L, (long)Math.Clamp(num, 1, 1000000) * 100L);
		}

		private static int Amount(int value, int minimum, int maximum)
		{
			if (value > 0)
			{
				return Math.Clamp(value, minimum, maximum);
			}
			return 0;
		}

		private static float Clamp(float value, float minimum, float maximum, float fallback)
		{
			if (!float.IsNaN(value) && !float.IsInfinity(value) && value != 0f)
			{
				return Math.Clamp(value, minimum, maximum);
			}
			return fallback;
		}
	}
}
