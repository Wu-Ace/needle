using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class ToolRaycast
	{
		private static readonly RaycastHit[] fanHits = new RaycastHit[256];

		public static bool FirstSolidHit(Ray ray, float distance, Transform ignored, out RaycastHit hit)
		{
			int num = Physics.RaycastNonAlloc(ray, fanHits, distance, -1, QueryTriggerInteraction.Ignore);
			RaycastHit[] array = ((num == fanHits.Length) ? Physics.RaycastAll(ray, distance, -1, QueryTriggerInteraction.Ignore) : fanHits);
			if (array != fanHits)
			{
				num = array.Length;
			}
			hit = default;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = array[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(ignored) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					hit = raycastHit;
				}
			}
			return hit.collider != null;
		}
	}
}
