using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BasketballCourt : MonoBehaviour
	{
		[SerializeField]
		private Transform hoopA;

		[SerializeField]
		private Transform hoopB;

		[SerializeField]
		private Transform ballSpawn;

		private float nextCheck;

		private float outsideSince = -1f;

		private void Start()
		{
			if (!FullGameFeatures.Enabled)
			{
				base.gameObject.SetActive(value: false);
			}
			else if (hoopA != null && hoopB != null)
			{
				HaySoccerPitch.Create(hoopA, hoopB, basketball: true);
			}
		}

		private void Update()
		{
			if (Time.time < nextCheck || ballSpawn == null)
			{
				return;
			}
			nextCheck = Time.time + 1f;
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null || !activeLocalDirector.IsSpawned || !activeLocalDirector.IsServer || activeLocalDirector.Phase != HayRunPhase.Searching)
			{
				return;
			}
			BasketballItem basketballItem = BuriedFindRuntimeCoordinator.SpawnCourtBasketballServer(activeLocalDirector, new Pose(ballSpawn.position, ballSpawn.rotation)) as BasketballItem;
			float num = ((hoopA != null && hoopB != null) ? Mathf.Max(20f, Vector3.Distance(hoopA.position, hoopB.position) * 0.5f + 8f) : 20f);
			if (basketballItem == null || basketballItem.IsHeld || basketballItem.InventoryStowed || Vector3.Distance(basketballItem.transform.position, ballSpawn.position) <= num)
			{
				outsideSince = -1f;
				return;
			}
			if (outsideSince < 0f)
			{
				outsideSince = Time.time;
			}
			if (!(Time.time - outsideSince < 5f))
			{
				basketballItem.ReturnToCourtServer(new Pose(ballSpawn.position, ballSpawn.rotation));
				outsideSince = -1f;
			}
		}
	}
}
