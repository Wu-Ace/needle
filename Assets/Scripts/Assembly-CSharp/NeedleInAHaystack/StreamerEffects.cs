using System;
using System.Globalization;

namespace NeedleInAHaystack
{
	public static class StreamerEffects
	{
		public const int Count = 24;

		public const float SlowSeconds = 20f;

		public const float SlowMultiplier = 0.5f;

		public const float SpeedSeconds = 20f;

		public const float FastMultiplier = 1.6f;

		public const float NoUpgradesSeconds = 60f;

		public const float NeedleRainSeconds = 25f;

		public const float MoonJumpSeconds = 20f;

		public const float NightSeconds = 45f;

		public const float MoonJumpVelocity = 1.9f;

		public const float MoonGravityScale = 0.35f;

		public const float NightFadeSeconds = 3f;

		public const float SnakeSeconds = 60f;

		public const float PillTripDelaySeconds = 1f;

		public const float ResetDelaySeconds = 10f;

		public const float AlertSeconds = 3.2f;

		public const float HayShare = 0.01f;

		public const int HayFloor = 2000;

		public const int HayCeiling = 5000;

		public const int MoneyFloorCredits = 10000;

		public const int QueueLimit = 24;

		public const float QueueIntervalSeconds = 0.35f;

		public const string LockSecondsName = "Lock upgrades for {0} seconds";

		public const string SavedAnnouncement = "Chat saved the haystack!";

		public const string SavingAnnouncement = "Chat is saving the haystack! {0} more to stop the reset!";

		public const string ResetSavesNotice = "Haystack reset in {0}s. Saves: {1}/{2}";

		public const string LockSecondsAnnouncement = "Chat locked upgrades for {0} seconds!";

		public const string ResetCountdownAnnouncement = "Chat will reset the haystack in {0} seconds!";

		public const string ResetCountdownNotice = "Haystack reset in {0}s";

		public static bool IsDefined(int value)
		{
			if (value >= 0)
			{
				return value < 24;
			}
			return false;
		}

		public static string Name(StreamerEffect effect)
		{
			return effect switch
			{
				StreamerEffect.AddHay => "Add hay to the haystack", 
				StreamerEffect.RemoveHay => "Remove hay from the haystack", 
				StreamerEffect.Tornado => "Summon a tornado", 
				StreamerEffect.Storm => "Start a storm", 
				StreamerEffect.NeedleRain => "Make it rain fake needles", 
				StreamerEffect.SupplyCrate => "Drop a supply crate", 
				StreamerEffect.AddMoney => "Give the crew money", 
				StreamerEffect.RemoveMoney => "Take money from the crew", 
				StreamerEffect.ResetMoney => "Reset the crew's money", 
				StreamerEffect.SlowMovement => "Slow everyone down", 
				StreamerEffect.SpeedBoost => "Speed everyone up", 
				StreamerEffect.NoUpgrades => "Lock upgrades for a minute", 
				StreamerEffect.SaveHaystack => "Save the haystack", 
				StreamerEffect.BeeSwarm => "Send a bee swarm", 
				StreamerEffect.HotPotato => "Drop a lit bomb", 
				StreamerEffect.Airstrike => "Call an airstrike", 
				StreamerEffect.LaunchStreamer => "Launch the streamer into the sky", 
				StreamerEffect.PillTrip => "Give the streamer a pill trip", 
				StreamerEffect.Snakes => "Release snakes", 
				StreamerEffect.LuckyHay => "Drop lucky hay", 
				StreamerEffect.FirstAid => "Heal the crew", 
				StreamerEffect.MoonJump => "Turn on moon jumps", 
				StreamerEffect.Nightfall => "Make it night", 
				_ => "Reset the haystack", 
			};
		}

		public static string LocalizedName(StreamerEffect effect, float lockSeconds = 60f)
		{
			if (effect != StreamerEffect.NoUpgrades || IsMinuteLock(lockSeconds))
			{
				return GameLocalization.Text(Name(effect));
			}
			return GameLocalization.Format("Lock upgrades for {0} seconds", (int)Math.Round(lockSeconds));
		}

		public static string SourceName(StreamerEffect effect, float lockSeconds = 60f)
		{
			if (effect != StreamerEffect.NoUpgrades || IsMinuteLock(lockSeconds))
			{
				return Name(effect);
			}
			return string.Format(CultureInfo.InvariantCulture, "Lock upgrades for {0} seconds", (int)Math.Round(lockSeconds));
		}

		internal static bool IsMinuteLock(float seconds)
		{
			return Math.Abs(seconds - 60f) < 0.5f;
		}

		public static string Announcement(StreamerEffect effect)
		{
			return effect switch
			{
				StreamerEffect.AddHay => "Chat added {0:N0} hay to the haystack!", 
				StreamerEffect.RemoveHay => "Chat took {0:N0} hay from the haystack!", 
				StreamerEffect.Tornado => "Chat summoned a tornado!", 
				StreamerEffect.Storm => "Chat called a storm!", 
				StreamerEffect.NeedleRain => "Chat made it rain fake needles!", 
				StreamerEffect.SupplyCrate => "Chat dropped a supply crate!", 
				StreamerEffect.AddMoney => "Chat sent the crew ${0:N0}!", 
				StreamerEffect.RemoveMoney => "Chat took ${0:N0} from the crew!", 
				StreamerEffect.ResetMoney => "Chat reset the crew's money!", 
				StreamerEffect.SlowMovement => "Chat slowed everyone down!", 
				StreamerEffect.SpeedBoost => "Chat sped everyone up!", 
				StreamerEffect.NoUpgrades => "Chat locked upgrades for a minute!", 
				StreamerEffect.SaveHaystack => "Chat saved the haystack!", 
				StreamerEffect.BeeSwarm => "Chat sent a bee swarm!", 
				StreamerEffect.HotPotato => "Chat dropped a lit bomb! Throw it or run!", 
				StreamerEffect.Airstrike => "Chat called an airstrike!", 
				StreamerEffect.LaunchStreamer => "Chat launched the streamer into the sky!", 
				StreamerEffect.PillTrip => "Chat gave the streamer a pill trip!", 
				StreamerEffect.Snakes => "Chat released snakes!", 
				StreamerEffect.LuckyHay => "Chat dropped lucky hay!", 
				StreamerEffect.FirstAid => "Chat healed the crew!", 
				StreamerEffect.MoonJump => "Chat turned on moon jumps!", 
				StreamerEffect.Nightfall => "Chat made it night!", 
				_ => "Chat reset the haystack!", 
			};
		}

		public static bool AnnouncesAmount(StreamerEffect effect)
		{
			if (effect != StreamerEffect.AddHay && effect != StreamerEffect.RemoveHay && effect != StreamerEffect.AddMoney)
			{
				return effect == StreamerEffect.RemoveMoney;
			}
			return true;
		}

		public static bool IsMoney(StreamerEffect effect)
		{
			if (effect != StreamerEffect.AddMoney && effect != StreamerEffect.RemoveMoney)
			{
				return effect == StreamerEffect.ResetMoney;
			}
			return true;
		}

		public static bool SumsAmount(StreamerEffect effect)
		{
			return AnnouncesAmount(effect);
		}

		public static int HayAmount(long totalHayPieces)
		{
			return (int)Math.Clamp(Math.Round((double)Math.Max(0L, totalHayPieces) * 0.009999999776482582), 2000.0, 5000.0);
		}

		public static int MoneyAmount(double creditsPerMinute)
		{
			double a = (double.IsFinite(creditsPerMinute) ? Math.Max(0.0, creditsPerMinute) : 0.0);
			return (int)Math.Min(536870911.0, Math.Max(10000.0, Math.Round(a)));
		}

		public static float NightAmount(double now, double until, float length)
		{
			double num = until - now;
			if (num <= 0.0 || length <= 0f || num > (double)length + 1.0)
			{
				return 0f;
			}
			return (float)Math.Clamp(Math.Min((double)length - num, num) / 3.0, 0.0, 1.0);
		}

		public static float SpeedMultiplier(double now, double slowUntil, double fastUntil)
		{
			return MovementMultiplier(now, slowUntil, fastUntil, 0.5f, 1.6f);
		}

		public static float MovementMultiplier(double now, double slowUntil, double fastUntil, float slowMultiplier, float fastMultiplier)
		{
			bool flag = now < slowUntil;
			bool flag2 = now < fastUntil;
			if (flag & flag2)
			{
				if (!(slowUntil >= fastUntil))
				{
					return fastMultiplier;
				}
				return slowMultiplier;
			}
			if (!flag)
			{
				if (!flag2)
				{
					return 1f;
				}
				return fastMultiplier;
			}
			return slowMultiplier;
		}

		public static bool ExcludesRecords(bool streamerMode, bool streamerModeUsed)
		{
			return streamerMode | streamerModeUsed;
		}
	}
}
