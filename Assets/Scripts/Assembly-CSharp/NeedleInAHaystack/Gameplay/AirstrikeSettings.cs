using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[CreateAssetMenu(fileName = "AirstrikeSettings", menuName = "Needle in a Haystack/Full Game/Airstrike Settings")]
	public sealed class AirstrikeSettings : ScriptableObject
	{
		private const string ResourcePath = "FullGameTools/AirstrikeSettings";

		private static AirstrikeSettings cached;

		[Header("Plane")]
		[Min(0.1f)]
		public float planeScaleMultiplier = 1f;

		[Tooltip("Bombing-run flight speed in metres per second. Approach uses the multiplier below.")]
		[Min(0.1f)]
		public float planeSpeed = 4f;

		[Tooltip("Approach speed relative to the slow bombing run.")]
		[Min(1f)]
		public float approachSpeedMultiplier = 4f;

		[Min(0f)]
		public float planeHeightOffset = 18f;

		[Min(0f)]
		public float approachLeadDistance = 160f;

		[HideInInspector]
		public float approachExtraDistance = 540f;

		[Min(0f)]
		public float departureLeadDistance = 60f;

		[HideInInspector]
		public float departureAcceleration = 1.2f;

		public float planeYawOffset = 180f;

		[Header("Bomb Run")]
		[Min(1f)]
		public int bombCount = 24;

		[Range(0.1f, 2f)]
		public float pathCoverage = 1f;

		[Min(1f)]
		public int lateralLanes = 3;

		[Min(0f)]
		public float lateralSpreadPerRadius = 0.2f;

		[Min(0f)]
		public float maximumLateralSpread = 7f;

		[Min(0.1f)]
		public float bombFallSeconds = 4f;

		[Min(0f)]
		public float bombFallPadding = 20f;

		[Min(0.1f)]
		public float minimumBombFallSpeed = 28f;

		[Min(0.01f)]
		public float blastRadiusMultiplier = 0.495f;

		[Tooltip("Scatter each drop randomly around its lane instead of a regular grid.")]
		public bool randomizeDrops = true;

		[Range(0f, 3f)]
		public float forwardScatter = 1.5f;

		[Header("Blast")]
		[Tooltip("Hay crater relative to the blast. Low values keep the haystack mostly intact.")]
		[Range(0.05f, 1f)]
		public float hayRemovalMultiplier = 0.3f;

		[Tooltip("Damage, push and explosion effect radius relative to the blast.")]
		[Min(0.1f)]
		public float effectRadiusMultiplier = 2f;

		[Header("Build-up")]
		[Tooltip("Silence between pressing the button and the plane arriving.")]
		[Min(0f)]
		public float activationDelaySeconds = 7f;

		[Range(0f, 1f)]
		public float musicVolume = 0.6f;

		[Range(0f, 1f)]
		public float sirenVolume = 0.35f;

		public static AirstrikeSettings Load()
		{
			if (cached != null)
			{
				return cached;
			}
			cached = Resources.Load<AirstrikeSettings>("FullGameTools/AirstrikeSettings");
			if (cached != null)
			{
				return cached;
			}
			cached = ScriptableObject.CreateInstance<AirstrikeSettings>();
			cached.hideFlags = HideFlags.HideAndDontSave;
			return cached;
		}

		internal static void ClearCachedForTests()
		{
			cached = null;
		}

		private void OnValidate()
		{
			planeScaleMultiplier = Mathf.Max(0.1f, planeScaleMultiplier);
			planeSpeed = Mathf.Max(0.1f, planeSpeed);
			approachSpeedMultiplier = Mathf.Max(1f, approachSpeedMultiplier);
			planeHeightOffset = Mathf.Max(0f, planeHeightOffset);
			approachLeadDistance = Mathf.Max(0f, approachLeadDistance);
			approachExtraDistance = Mathf.Max(0f, approachExtraDistance);
			departureLeadDistance = Mathf.Max(0f, departureLeadDistance);
			departureAcceleration = Mathf.Max(0f, departureAcceleration);
			bombCount = Mathf.Max(1, bombCount);
			pathCoverage = Mathf.Clamp(pathCoverage, 0.1f, 2f);
			lateralLanes = Mathf.Max(1, lateralLanes);
			lateralSpreadPerRadius = Mathf.Max(0f, lateralSpreadPerRadius);
			maximumLateralSpread = Mathf.Max(0f, maximumLateralSpread);
			bombFallSeconds = Mathf.Max(0.1f, bombFallSeconds);
			bombFallPadding = Mathf.Max(0f, bombFallPadding);
			minimumBombFallSpeed = Mathf.Max(0.1f, minimumBombFallSpeed);
			blastRadiusMultiplier = Mathf.Max(0.01f, blastRadiusMultiplier);
			forwardScatter = Mathf.Clamp(forwardScatter, 0f, 3f);
			hayRemovalMultiplier = Mathf.Clamp(hayRemovalMultiplier, 0.05f, 1f);
			effectRadiusMultiplier = Mathf.Max(0.1f, effectRadiusMultiplier);
			activationDelaySeconds = Mathf.Max(0f, activationDelaySeconds);
			musicVolume = Mathf.Clamp01(musicVolume);
			sirenVolume = Mathf.Clamp01(sirenVolume);
		}
	}
}
