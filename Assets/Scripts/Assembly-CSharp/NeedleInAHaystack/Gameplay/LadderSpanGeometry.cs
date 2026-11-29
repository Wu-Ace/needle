using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class LadderSpanGeometry : MonoBehaviour
	{
		public const float GridStep = 0.5f;

		private const string GeneratedName = "Dynamic ladder grid";

		private Vector3 builtEncoded;

		private bool builtPreview;

		public void Configure(Vector3 encoded, bool preview)
		{
			if (!LadderSpan.IsDynamic(encoded) || ((builtEncoded - encoded).sqrMagnitude < 0.0001f && builtPreview == preview && base.transform.Find("Dynamic ladder grid") != null))
			{
				return;
			}
			builtEncoded = encoded;
			builtPreview = preview;
			Transform transform = base.transform.Find("Dynamic ladder grid");
			Material material = null;
			Material material2 = null;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(transform != null) || !renderer.transform.IsChildOf(transform))
				{
					if (material == null)
					{
						material = renderer.sharedMaterial;
					}
					else if (material2 == null)
					{
						material2 = renderer.sharedMaterial;
					}
					renderer.enabled = false;
				}
			}
			if ((object)material2 == null)
			{
				material2 = material;
			}
			Material material3 = global::RecoveryArt.LoadMaterial("Automation/Materials/Ladder_GridWood");
			if (material3 != null)
			{
				material = (material2 = material3);
			}
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				if (transform == null || !collider.transform.IsChildOf(transform))
				{
					collider.enabled = false;
				}
			}
			if (transform != null)
			{
				transform.name = "Retired dynamic ladder";
				transform.gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					Object.Destroy(transform.gameObject);
				}
				else
				{
					Object.DestroyImmediate(transform.gameObject);
				}
			}
			Transform transform2 = new GameObject("Dynamic ladder grid").transform;
			transform2.SetParent(base.transform, worldPositionStays: false);
			Vector3 vector = LadderSpan.LocalBottom(encoded);
			Vector3 vector2 = LadderSpan.LocalTop(encoded);
			Vector3 normalized = (vector2 - vector).normalized;
			float num = Vector3.Distance(vector, vector2);
			Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normalized);
			Vector3 forward = Vector3.forward;
			CreatePart(transform2, "Left rail", (vector + vector2) * 0.5f - forward * 0.43f, new Vector3(0.12f, num, 0.12f), rotation, material, preview);
			CreatePart(transform2, "Right rail", (vector + vector2) * 0.5f + forward * 0.43f, new Vector3(0.12f, num, 0.12f), rotation, material, preview);
			int num2 = Mathf.Max(2, Mathf.FloorToInt(num / 0.5f) + 1);
			for (int j = 0; j < num2; j++)
			{
				float num3 = Mathf.Min(num, (float)j * 0.5f);
				CreatePart(transform2, $"Grid rung {j + 1}", vector + normalized * num3, new Vector3(0.1f, 0.075f, 0.86f), rotation, material2, preview);
			}
			if ((float)(num2 - 1) * 0.5f < num - 0.12f)
			{
				CreatePart(transform2, "Top grid rung", vector2, new Vector3(0.1f, 0.075f, 0.86f), rotation, material2, preview);
			}
			CreatePart(transform2, "Left platform attachment", vector2 - forward * 0.43f + normalized * 0.16f, new Vector3(0.18f, 0.34f, 0.16f), rotation, material, preview);
			CreatePart(transform2, "Right platform attachment", vector2 + forward * 0.43f + normalized * 0.16f, new Vector3(0.18f, 0.34f, 0.16f), rotation, material, preview);
		}

		private static void CreatePart(Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material, bool preview)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = rotation;
			gameObject.transform.localScale = scale;
			if (gameObject.TryGetComponent<Renderer>(out var component))
			{
				component.sharedMaterial = material;
			}
			if (preview && gameObject.TryGetComponent<Collider>(out var component2))
			{
				component2.enabled = false;
				if (Application.isPlaying)
				{
					Object.Destroy(component2);
				}
				else
				{
					Object.DestroyImmediate(component2);
				}
			}
		}
	}
}
