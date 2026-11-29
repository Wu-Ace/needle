using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(GrabbableBody))]
	public sealed class ObjectiveCriticalProp : MonoBehaviour
	{
		public static bool IsProtected(GrabbableBody body)
		{
			if (body != null)
			{
				return body.GetComponent<ObjectiveCriticalProp>() != null;
			}
			return false;
		}
	}
}
