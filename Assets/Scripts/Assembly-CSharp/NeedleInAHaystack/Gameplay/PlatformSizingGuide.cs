using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlatformSizingGuide : MonoBehaviour
	{
		private readonly LineRenderer[] arrows = new LineRenderer[4];

		private Material material;

		public void Show(Pose pose, Vector3 size, Camera camera)
		{
			if (camera == null)
			{
				base.gameObject.SetActive(value: false);
				return;
			}
			base.gameObject.SetActive(value: true);
			if (material == null)
			{
				material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
				material.color = new Color(0.08f, 0.38f, 0.14f, 1f);
				for (int i = 0; i < arrows.Length; i++)
				{
					GameObject obj = new GameObject("Sizing arrow");
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
					lineRenderer.sharedMaterial = material;
					lineRenderer.useWorldSpace = true;
					lineRenderer.positionCount = 5;
					float startWidth = (lineRenderer.endWidth = 0.025f);
					lineRenderer.startWidth = startWidth;
					lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
					lineRenderer.receiveShadows = false;
					arrows[i] = lineRenderer;
				}
			}
			Vector3 vector = pose.rotation * Vector3.right;
			Vector3 vector2 = pose.rotation * Vector3.up;
			Vector3 vector3 = pose.position + vector2 * (size.y + 0.35f);
			Vector3 vector4 = pose.rotation * Vector3.forward;
			float num2 = ((Vector3.Dot(camera.transform.position - vector3, vector4) >= 0f) ? 1 : (-1));
			Vector3 vector5 = vector3 + vector4 * (num2 * (size.z * 0.5f + 0.25f));
			Draw(arrows[0], vector3 + vector * (size.x * 0.5f + 0.2f), vector, vector2);
			Draw(arrows[1], vector3 - vector * (size.x * 0.5f + 0.2f), -vector, vector2);
			Draw(arrows[2], vector5 + vector2 * 0.1f, vector2, vector);
			Draw(arrows[3], vector5 - vector2 * 0.2f, -vector2, vector);
		}

		public void ShowLadder(Vector3 lower, Vector3 upper, Camera camera)
		{
			Show(new Pose(lower, Quaternion.identity), Vector3.zero, camera);
			if (!(camera == null))
			{
				Vector3 vector = Vector3.ProjectOnPlane(lower - upper, Vector3.up).normalized;
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = Vector3.forward;
				}
				Vector3 vector2 = lower + Vector3.up * 0.35f;
				Draw(arrows[0], vector2 + vector * 0.2f, vector, Vector3.up);
				Draw(arrows[1], vector2 - vector * 0.2f, -vector, Vector3.up);
				Draw(arrows[2], vector2 + Vector3.up * 0.2f, Vector3.up, vector);
				Draw(arrows[3], vector2 - Vector3.up * 0.1f, -Vector3.up, vector);
			}
		}

		private static void Draw(LineRenderer line, Vector3 start, Vector3 direction, Vector3 side)
		{
			Vector3 vector = start + direction * 0.5f;
			line.SetPosition(0, start);
			line.SetPosition(1, vector);
			line.SetPosition(2, vector - direction * 0.14f + side * 0.12f);
			line.SetPosition(3, vector);
			line.SetPosition(4, vector - direction * 0.14f - side * 0.12f);
		}

		private void OnDestroy()
		{
			if (material != null)
			{
				Object.Destroy(material);
			}
		}
	}
}
