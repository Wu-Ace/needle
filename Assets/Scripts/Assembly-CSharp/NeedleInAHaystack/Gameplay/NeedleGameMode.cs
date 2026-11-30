using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleGameMode
	{
		public const bool TimeOfDayMovementEnabled = true;

		public const float FixedDayNightAmount = 0f;

		public const bool StormsEnabled = true;

		public static bool ProjectEnabled => true;

		public static bool IsGameplayScene(Component context)
		{
			if (context != null)
			{
				return IsGameplayScene(context.gameObject.scene);
			}
			return false;
		}

		internal static bool IsFreePlayScene(Component context)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (context != null && activeServerDirector != null && activeServerDirector.IsFreePlay)
			{
				return activeServerDirector.gameObject.scene == context.gameObject.scene;
			}
			return false;
		}

		public static bool IsGameplayScene(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return false;
			}
			if (ProjectEnabled && (string.Equals(scene.name, "NeedleInAHaystack", StringComparison.Ordinal) || string.Equals(scene.name, "NeedleFarm", StringComparison.Ordinal)))
			{
				return true;
			}
			NeedleTerrainLevelIntegration[] array = UnityEngine.Object.FindObjectsByType<NeedleTerrainLevelIntegration>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (NeedleTerrainLevelIntegration needleTerrainLevelIntegration in array)
			{
				if (needleTerrainLevelIntegration != null && needleTerrainLevelIntegration.gameObject.scene.handle == scene.handle)
				{
					return true;
				}
			}
			return false;
		}

		public static void ForceNeutralEnvironment()
		{
			OutdoorWindField.GlobalNightStrength = 0f;
		}
	}
}
