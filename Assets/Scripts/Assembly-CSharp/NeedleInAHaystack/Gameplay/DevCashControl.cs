using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DevCashControl : MonoBehaviour
	{
		internal static readonly Color ButtonColor = new Color(0.2f, 0.78f, 0.3f, 1f);

		internal const int GrantPerPress = 1000000000;

		private static readonly RaycastHit[] Hits = new RaycastHit[128];

		public HaystackDirector Director { get; private set; }

		public string Action => "Get $10,000,000";

		public void Configure(HaystackDirector director)
		{
			Director = director;
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out DevCashControl control)
		{
			control = null;
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Mathf.Min(Physics.RaycastNonAlloc(new Ray(transform.position, transform.forward), Hits, 3.5f, -1, QueryTriggerInteraction.Ignore), Hits.Length);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					control = raycastHit.collider.GetComponentInParent<DevCashControl>();
				}
			}
			if (control != null)
			{
				return control.Director != null;
			}
			return false;
		}
	}
}
