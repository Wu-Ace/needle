using System;

namespace NeedleInAHaystack
{
	public static class GraphicsQualityPresets
	{
		public const int Count = 3;

		public static readonly string[] Names = new string[3] { "Low", "Medium", "High" };

		public static void Apply(LocalGameSettings settings, int preset)
		{
			if (settings == null)
			{
				throw new ArgumentNullException("settings");
			}
			preset = Math.Max(0, Math.Min(preset, 2));
			settings.qualityPreset = preset;
			settings.renderScale = preset switch
			{
				1 => 0.85f, 
				0 => 0.7f, 
				_ => 1f, 
			};
			settings.shadowsEnabled = preset > 0;
			settings.shadowResolution = preset;
			settings.textureQuality = ((preset == 0) ? 1 : 0);
			settings.antiAliasing = preset switch
			{
				1 => 4, 
				0 => 1, 
				_ => 8, 
			};
			settings.postProcessing = preset > 0;
			settings.bloom = preset > 0;
			settings.motionBlur = false;
			settings.reducedParticles = preset == 0;
		}

		public static float ShadowDistanceScale(int preset)
		{
			if (preset > 0)
			{
				if (preset != 1)
				{
					return 1f;
				}
				return 0.7f;
			}
			return 0.45f;
		}

		public static float LodBiasScale(int preset)
		{
			if (preset > 0)
			{
				if (preset != 1)
				{
					return 1f;
				}
				return 0.75f;
			}
			return 0.5f;
		}
	}
}
