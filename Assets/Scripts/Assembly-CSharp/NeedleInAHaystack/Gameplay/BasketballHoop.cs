using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BasketballHoop : MonoBehaviour
	{
		internal static readonly HashSet<BasketballHoop> Active = new HashSet<BasketballHoop>();

		[SerializeField]
		[Min(0.3f)]
		private float radius = 0.53f;

		public float Radius => radius;

		private void OnEnable()
		{
			Active.Add(this);
		}

		private void OnDisable()
		{
			Active.Remove(this);
		}

		public static bool CrossedRim(Vector3 previous, Vector3 current, Vector3 center, float radius)
		{
			if (previous.y <= center.y || current.y > center.y)
			{
				return false;
			}
			float t = (previous.y - center.y) / (previous.y - current.y);
			Vector3 vector = Vector3.Lerp(previous, current, t) - center;
			return vector.x * vector.x + vector.z * vector.z <= Mathf.Pow(Mathf.Max(0f, radius - 0.3f), 2f);
		}
	}
}
