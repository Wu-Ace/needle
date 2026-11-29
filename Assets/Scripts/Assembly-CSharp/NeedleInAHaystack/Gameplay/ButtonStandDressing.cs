using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ButtonStandDressing
	{
		internal const string ModelName = "Button stand";

		private const string PostName = "Square post";

		internal static void Apply(Transform control)
		{
			if (control == null || control.Find("Button stand") != null)
			{
				return;
			}
			Transform transform = control.Find("Square post");
			if (transform == null)
			{
				return;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("MachineRemakes/ButtonStand");
			if (!(gameObject == null))
			{
				float num = transform.localPosition.y - transform.localScale.y * 0.5f;
				GameObject gameObject2 = Object.Instantiate(gameObject, control, worldPositionStays: false);
				gameObject2.name = "Button stand";
				gameObject2.transform.localPosition = new Vector3(0f, num, 0f);
				Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					Object.Destroy(componentsInChildren[i]);
				}
				MachineRemakes.ApplyPalette(gameObject2);
				if (transform.TryGetComponent<Renderer>(out var component))
				{
					component.enabled = false;
				}
				GameObject gameObject3 = new GameObject("Button stand foot");
				gameObject3.transform.SetParent(control, worldPositionStays: false);
				gameObject3.transform.localPosition = new Vector3(0f, num + 0.02f, 0.16f);
				gameObject3.AddComponent<BoxCollider>().size = new Vector3(0.46f, 0.04f, 0.46f);
			}
		}
	}
}
