using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuVistaIdle : MonoBehaviour
	{
		[SerializeField]
		private Transform chest;

		[SerializeField]
		private Transform head;

		[SerializeField]
		[Min(0.01f)]
		private float breathRate = 0.22f;

		[SerializeField]
		[Range(0f, 6f)]
		private float breathDegrees = 0.55f;

		[SerializeField]
		[Range(0f, 8f)]
		private float headSwayDegrees = 2.4f;

		[SerializeField]
		private float phaseOffset;

		private Quaternion chestRest;

		private Quaternion headRest;

		private bool captured;

		public void Configure(Transform chestBone, Transform headBone)
		{
			Configure(chestBone, headBone, 0f);
		}

		public void Configure(Transform chestBone, Transform headBone, float configuredPhaseOffset)
		{
			chest = chestBone;
			head = headBone;
			phaseOffset = configuredPhaseOffset;
		}

		private void LateUpdate()
		{
			if (!captured)
			{
				if (chest != null)
				{
					chestRest = chest.localRotation;
				}
				if (head != null)
				{
					headRest = head.localRotation;
				}
				captured = true;
			}
			float time = Time.time;
			if (chest != null)
			{
				float x = Mathf.Sin(time * breathRate * MathF.PI * 2f + phaseOffset) * breathDegrees;
				chest.localRotation = chestRest * Quaternion.Euler(x, 0f, 0f);
			}
			if (head != null)
			{
				float y = Mathf.Sin(time * 0.21f + phaseOffset * 0.73f) * headSwayDegrees;
				float x2 = Mathf.Sin(time * 0.13f + 1.7f + phaseOffset * 1.13f) * headSwayDegrees * 0.45f;
				head.localRotation = headRest * Quaternion.Euler(x2, y, 0f);
			}
		}
	}
}
