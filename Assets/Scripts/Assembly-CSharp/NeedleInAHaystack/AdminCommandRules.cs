using System;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	public static class AdminCommandRules
	{
		public const int ClawCashPrizeArgument = 4;

		public static bool IsValid(AdminCommand command, int argument, float value, float secondary)
		{
			if (!float.IsFinite(value) || !float.IsFinite(secondary))
			{
				return false;
			}
			switch (command)
			{
			case AdminCommand.GiveCash:
				return argument > 0;
			case AdminCommand.HealCrew:
			case AdminCommand.ResetLevel:
			case AdminCommand.SwitchBiome:
			case AdminCommand.SpawnAsPlayer:
			case AdminCommand.SpawnNeedle:
			case AdminCommand.RestartTutorial:
				return true;
			case AdminCommand.Weather:
				return argument >= 0 && argument <= 255 && Enum.IsDefined(typeof(WeatherHazardDirector.DebugWeatherScenario), (WeatherHazardDirector.DebugWeatherScenario)argument) && value >= 0.05f && value <= 3f;
			case AdminCommand.WindPower:
				return value >= 0.05f && value <= 3f;
			case AdminCommand.Clock:
				return value >= 0.25f && value <= 8f && secondary >= -1f && secondary <= 1f;
			case AdminCommand.SpawnHay:
				return argument >= 0 && argument <= 3;
			case AdminCommand.SpawnBuriedFind:
				return argument >= 0 && argument <= 255 && Enum.IsDefined(typeof(BuriedFindType), (BuriedFindType)argument);
			case AdminCommand.SpawnClawPrize:
				return argument >= 0 && argument <= 7;
			case AdminCommand.ExplosionSize:
				return value >= 0.25f && value <= 10f;
			case AdminCommand.SetInvisible:
			case AdminCommand.SetFlight:
			case AdminCommand.UnlockAll:
			case AdminCommand.SetGhost:
				return argument == 0 || argument == 1;
			case AdminCommand.SpawnObject:
				return AdminSpawnCatalog.IsValidArgument(argument);
			case AdminCommand.SpawnNeedleKind:
				return AdminNeedleBoardPolicy.IsValidNeedle(argument);
			case AdminCommand.NeedleBoard:
				return AdminNeedleBoardPolicy.IsValidBoardArgument(argument);
			case AdminCommand.MaxCraneLines:
				return argument == 1;
			case AdminCommand.SetVisibleTo:
				return argument >= -2;
			default:
				return false;
			}
		}
	}
}
