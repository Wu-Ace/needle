using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CritterLiveliness : MonoBehaviour
	{
		[SerializeField]
		private GrabbableBody grabbable;

		[Tooltip("The model child to animate; defaults to the first child.")]
		[SerializeField]
		private Transform visual;

		[Tooltip("Degrees of idle tremble while wandering free.")]
		[SerializeField]
		[Min(0f)]
		private float idleTrembleDegrees = 0.8f;

		[Tooltip("Degrees of struggle while a hand holds the body.")]
		[SerializeField]
		[Min(0f)]
		private float heldStruggleDegrees = 9f;

		[SerializeField]
		[Min(0.1f)]
		private float struggleHertz = 6.5f;

		private Quaternion visualRestLocalRotation;

		private float seed;

		private float struggleBlend;

		private void Awake()
		{
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			if (visual == null && base.transform.childCount > 0)
			{
				visual = base.transform.GetChild(0);
			}
			if (visual != null)
			{
				visualRestLocalRotation = visual.localRotation;
			}
			seed = (float)(GetInstanceID() & 0xFFFF) * 0.37f;
		}

		private void LateUpdate()
		{
			if (!(visual == null))
			{
				bool flag = grabbable != null && grabbable.HasAnyReservation;
				struggleBlend = Mathf.MoveTowards(struggleBlend, flag ? 1f : 0f, Time.deltaTime * 4f);
				float time = Time.time;
				float num = Mathf.Lerp(idleTrembleDegrees, heldStruggleDegrees, struggleBlend);
				float num2 = Mathf.Lerp(2.2f, struggleHertz, struggleBlend);
				float x = (Mathf.PerlinNoise(seed, time * num2) - 0.5f) * 2f * num;
				float z = (Mathf.PerlinNoise(seed + 11.7f, time * num2 * 0.9f) - 0.5f) * 2f * num;
				float y = (Mathf.PerlinNoise(seed + 23.3f, time * num2 * 1.15f) - 0.5f) * 2f * num * 1.6f;
				visual.localRotation = visualRestLocalRotation * Quaternion.Euler(x, y, z);
			}
		}

		public void SetLively(bool lively)
		{
			if (base.enabled != lively)
			{
				base.enabled = lively;
				if (!lively && !(visual == null))
				{
					visual.localRotation = visualRestLocalRotation;
				}
			}
		}
	}
}
