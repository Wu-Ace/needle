using System;

namespace NeedleInAHaystack
{
	public static class RoyaleConfig
	{
		private static RoyaleMatchSettings Settings => RoyaleMatchSettings.Current;

		public static int MaximumPlayers => Math.Clamp(Settings.MaxPlayers, 2, 50);

		public static int MinimumPlayers => Math.Max(1, Settings.MinPlayers);

		public static float FastCountdownShare => Settings.FastCountdownShare;

		public static float CountdownSeconds => Settings.CountdownSeconds;

		public static float FastCountdownSeconds => Math.Min(Settings.CountdownSeconds, Settings.FastCountdownSeconds);

		public static float VictorySeconds => Settings.VictorySeconds;

		public static float HoldSeconds => Settings.HoldSeconds;

		public static float RespawnSeconds => Settings.RespawnSeconds;

		public static float KillCreditSeconds => Settings.KillCreditSeconds;

		public static bool KnockoutDrops => Settings.KnockoutDrops;

		public static float SupplyFirstMinimum => Settings.SupplyFirstMinimum;

		public static float SupplyFirstMaximum => Math.Max(SupplyFirstMinimum, Settings.SupplyFirstMaximum);

		public static float SupplyGapMinimum => Settings.SupplyGapMinimum;

		public static float SupplyGapMaximum => Math.Max(SupplyGapMinimum, Settings.SupplyGapMaximum);

		public static int SupplyCrates => Settings.SupplyCrates;

		public static int SupplyMaximumCrates => Settings.SupplyMaximumCrates;

		public static float SupplyCrateSpacing => Settings.SupplyCrateSpacing;

		public static float SupplyLeadSeconds => Settings.SupplyLeadSeconds;

		public static float SupplyTailSeconds => Settings.SupplyTailSeconds;

		public static float SupplyDescentSeconds => Settings.SupplyDescentSeconds;

		public static float PriceFactor => Settings.PriceFactor;

		public static long StartingMoney => Math.Max(0L, Settings.StartingMoney);

		public static float MusicFadeInSeconds => Settings.MusicFadeInSeconds;

		public static float DigBurst => Settings.DigBurst;

		public static float DigPerSecond => Settings.DigPerSecond;
	}
}
