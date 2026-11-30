using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class PlanePropellerSpinner : MonoBehaviour
	{
		[Tooltip("Full rotations per second at cruise. Fast enough to blur, per real props.")]
		[SerializeField]
		[Min(0.1f)]
		private float rotationsPerSecond = 14f;

		private readonly List<Transform> blades = new List<Transform>();

		private bool searched;

		private void OnEnable()
		{
			searched = false;
		}

		private void Update()
		{
			if (!searched)
			{
				searched = true;
				blades.Clear();
				Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform in componentsInChildren)
				{
					string text = transform.name.ToLowerInvariant();
					if (text.Contains("prop") || text.Contains("rotor") || text.Contains("spinner"))
					{
						blades.Add(transform);
					}
				}
			}
			if (blades.Count == 0)
			{
				return;
			}
			float angle = rotationsPerSecond * 360f * Time.deltaTime;
			for (int j = 0; j < blades.Count; j++)
			{
				Transform transform2 = blades[j];
				if (!(transform2 == null))
				{
					transform2.Rotate(base.transform.forward, angle, Space.World);
				}
			}
		}
	}
}
