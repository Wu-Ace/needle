using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class FindsClearControl : MonoBehaviour
	{
		internal static readonly Color ButtonColor = new Color(0.22f, 0.52f, 0.95f, 1f);

		private static readonly RaycastHit[] Hits = new RaycastHit[128];

		internal const string Description = "Sells the kinds of dug-up finds you choose. Finds you hold or display are kept.";

		public HaystackDirector Director { get; private set; }

		public string Action => "Sell finds";

		public void Configure(HaystackDirector director)
		{
			Director = director;
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out FindsClearControl control)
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
					control = raycastHit.collider.GetComponentInParent<FindsClearControl>();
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
