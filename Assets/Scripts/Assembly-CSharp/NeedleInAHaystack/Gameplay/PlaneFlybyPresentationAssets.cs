using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[CreateAssetMenu(fileName = "PlaneFlybyPresentationAssets", menuName = "Needle in a Haystack/Plane Flyby Presentation Assets")]
	public sealed class PlaneFlybyPresentationAssets : ScriptableObject
	{
		[SerializeField]
		private GameObject supplyPlanePrefab;

		[SerializeField]
		private GameObject parachutePrefab;

		public GameObject SupplyPlanePrefab => supplyPlanePrefab;

		public GameObject ParachutePrefab => parachutePrefab;

		public void Configure(GameObject plane, GameObject parachute)
		{
			supplyPlanePrefab = plane;
			parachutePrefab = parachute;
		}
	}
}
