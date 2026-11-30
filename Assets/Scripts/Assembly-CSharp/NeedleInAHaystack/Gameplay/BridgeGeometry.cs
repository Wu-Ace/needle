using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BridgeGeometry : MonoBehaviour
	{
		internal const string SpanName = "Bridge span";

		private Vector3 applied;

		private bool preview;

		public void ConfigurePreview()
		{
			preview = true;
		}

		public void Apply(Vector3 requested)
		{
			Vector3 vector = BridgeSpan.Normalize(requested);
			Transform transform = base.transform.Find("Bridge span");
			if (transform != null && applied == vector)
			{
				return;
			}
			applied = vector;
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
				transform.name = "Retired bridge span";
				if (Application.isPlaying)
				{
					Object.Destroy(transform.gameObject);
				}
				else
				{
					Object.DestroyImmediate(transform.gameObject);
				}
			}
			Transform transform2 = new GameObject("Bridge span").transform;
			transform2.SetParent(base.transform, worldPositionStays: false);
			transform2.localRotation = BridgeSpan.SpanRotation(vector);
			float num = BridgeSpan.Length(vector);
			int num2 = SegmentCount(num);
			float num3 = num / (float)num2;
			GameObject gameObject = global::RecoveryArt.LoadModel("MachineRemakes/Bridge");
			if (gameObject != null)
			{
				for (int i = 0; i < num2; i++)
				{
					Transform transform3 = Holder(transform2, "Segment " + i, (0f - num) * 0.5f + ((float)i + 0.5f) * num3);
					transform3.localScale = new Vector3(1f, 1f, num3);
					DeckStructureVisuals.InstantiatePart(gameObject, "Segment", transform3);
				}
				for (int j = 0; j <= num2; j++)
				{
					if (j % 2 == 0 || j == num2)
					{
						DeckStructureVisuals.InstantiatePart(gameObject, "Posts", Holder(transform2, "Posts " + j, (0f - num) * 0.5f + (float)j * num3));
					}
				}
				DeckStructureVisuals.InstantiatePart(gameObject, "EndBeam", Holder(transform2, "End beam low", (0f - num) * 0.5f + 0.05f));
				DeckStructureVisuals.InstantiatePart(gameObject, "EndBeam", Holder(transform2, "End beam high", num * 0.5f - 0.05f));
				DeckStructureVisuals.ApplyPalette(transform2.gameObject);
			}
			else
			{
				GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
				Object.DestroyImmediate(obj.GetComponent<Collider>());
				obj.name = "Bridge plate";
				obj.transform.SetParent(transform2, worldPositionStays: false);
				obj.transform.localPosition = new Vector3(0f, -0.06f, 0f);
				obj.transform.localScale = new Vector3(2f, 0.12f, num);
				obj.GetComponent<Renderer>().sharedMaterial = MachineRemakes.SlotMaterial("Working", Color.white);
			}
			if (!preview)
			{
				float num4 = ((vector.y < 0.01f) ? 0.05f : 0f);
				AddBox(transform2, "Walk deck", new Vector3(0f, -0.06f, 0f), new Vector3(2f, 0.12f, num + num4 * 2f));
				for (int k = -1; k <= 1; k += 2)
				{
					AddBox(transform2, (k < 0) ? "Railing left" : "Railing right", new Vector3((float)k * 0.95f, 0.55f, 0f), new Vector3(0.1f, 1.1f, num));
				}
			}
		}

		public static int SegmentCount(float length)
		{
			return Mathf.Max(1, Mathf.RoundToInt(length));
		}

		private static Transform Holder(Transform span, string name, float z)
		{
			Transform obj = new GameObject(name).transform;
			obj.SetParent(span, worldPositionStays: false);
			obj.localPosition = new Vector3(0f, 0f, z);
			return obj;
		}

		private static void AddBox(Transform span, string name, Vector3 center, Vector3 size)
		{
			GameObject obj = new GameObject(name);
			obj.transform.SetParent(span, worldPositionStays: false);
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.center = center;
			boxCollider.size = size;
		}
	}
}
