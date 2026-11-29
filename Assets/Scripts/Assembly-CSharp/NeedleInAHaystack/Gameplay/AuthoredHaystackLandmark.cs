using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class AuthoredHaystackLandmark : MonoBehaviour
	{
		[SerializeField]
		private HayDomeRenderer domeRenderer;

		[SerializeField]
		private HayExcavationCollider excavationCollider;

		private Vector3 synchronizedWorldPosition = new Vector3(float.PositiveInfinity, 0f, 0f);

		public HayDomeRenderer DomeRenderer => domeRenderer;

		public HayExcavationCollider ExcavationCollider => excavationCollider;

		public void Configure(HayDomeRenderer configuredRenderer, HayExcavationCollider configuredCollider)
		{
			domeRenderer = configuredRenderer;
			excavationCollider = configuredCollider;
			SynchronizeNow();
		}

		private void Awake()
		{
			SynchronizeNow();
		}

		private void OnEnable()
		{
			SynchronizeNow();
		}

		private void OnValidate()
		{
			ResolveReferences();
			synchronizedWorldPosition = new Vector3(float.PositiveInfinity, 0f, 0f);
		}

		private void Update()
		{
			if (!((base.transform.position - synchronizedWorldPosition).sqrMagnitude < 1E-07f))
			{
				SynchronizeNow();
			}
		}

		public void SynchronizeNow()
		{
			ResolveReferences();
			Vector3 position = base.transform.position;
			if (domeRenderer != null)
			{
				domeRenderer.SetWorldCenter(position);
			}
			if (excavationCollider != null)
			{
				excavationCollider.SetWorldCenter(position);
			}
			synchronizedWorldPosition = position;
			base.transform.hasChanged = false;
		}

		private void ResolveReferences()
		{
			if (domeRenderer == null)
			{
				domeRenderer = GetComponentInChildren<HayDomeRenderer>(includeInactive: true);
			}
			if (excavationCollider == null)
			{
				excavationCollider = GetComponentInChildren<HayExcavationCollider>(includeInactive: true);
			}
		}
	}
}
