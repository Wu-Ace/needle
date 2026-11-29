using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class GrassFootprintOccluder : MonoBehaviour
	{
		[Tooltip("Distance inside the collider edge occupied by the soft transition. Small props need a narrow inset so their entire interior actually reaches zero grass.")]
		[SerializeField]
		[Min(0.001f)]
		private float fullHideInset = 0.001f;

		[Tooltip("Distance outside the collider edge over which grass smoothly returns.")]
		[SerializeField]
		[Min(0.001f)]
		private float outerFeather = 0.18f;

		[Tooltip("Extra distance beyond the physical edge that reaches fully hidden. This catches grass whose planted pivot is outside a small prop but whose blades lean through it.")]
		[SerializeField]
		[Min(0f)]
		private float fullHideOutset = 0.12f;

		[Tooltip("Uses a stable authored footprint instead of combining every child collider. Useful for players, whose animated hands and ragdoll colliders must not enlarge the patch of hidden grass.")]
		[SerializeField]
		private bool useCustomLocalBounds;

		[SerializeField]
		private Vector3 customLocalCenter = new Vector3(0f, 0.12f, 0f);

		[SerializeField]
		private Vector3 customLocalSize = new Vector3(1.45f, 0.24f, 1.45f);

		internal float FullHideInset => Mathf.Max(0.001f, fullHideInset);

		internal float OuterFeather => Mathf.Max(0.001f, outerFeather);

		internal float FullHideOutset => Mathf.Max(0f, fullHideOutset);

		internal bool IsStatic { get; private set; }

		internal bool RoundFootprint { get; private set; }

		private void OnEnable()
		{
			GrassFootprintRegistry.Register(this);
		}

		private void OnDisable()
		{
			GrassFootprintRegistry.Unregister(this);
		}

		internal void SetCustomLocalBounds(Bounds bounds)
		{
			IsStatic = true;
			useCustomLocalBounds = true;
			customLocalCenter = bounds.center;
			customLocalSize = bounds.size;
		}

		internal void SetCustomRoundFootprint(Bounds bounds, float feather)
		{
			SetCustomLocalBounds(bounds);
			RoundFootprint = true;
			outerFeather = Mathf.Max(0.001f, feather);
		}

		internal bool TryGetCustomLocalBounds(out Bounds bounds)
		{
			bounds = new Bounds(size: new Vector3(Mathf.Max(0.02f, Mathf.Abs(customLocalSize.x)), Mathf.Max(0.02f, Mathf.Abs(customLocalSize.y)), Mathf.Max(0.02f, Mathf.Abs(customLocalSize.z))), center: customLocalCenter);
			return useCustomLocalBounds;
		}
	}
}
