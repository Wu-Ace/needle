using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlatformDimensions : MonoBehaviour
	{
		public static readonly Vector3 Default = new Vector3(5f, 3f, 5f);

		private Transform[] parts;

		private Vector3[] positions;

		private Vector3[] scales;

		private bool[] activeParts;

		private readonly List<GameObject> extraTiles = new List<GameObject>();

		private Vector3 applied;

		private int appliedTiles;

		private bool preview;

		public void ConfigurePreview()
		{
			preview = true;
		}

		public static Vector3 Normalize(Vector3 size)
		{
			if (size == Vector3.zero)
			{
				return Default;
			}
			return new Vector3(Axis(size.x, 5f, 2f, 20f), Axis(size.y, 3f, 1.5f, 9f), Axis(size.z, 5f, 2f, 10f));
			static float Axis(float value, float fallback, float min, float max)
			{
				if (!float.IsFinite(value))
				{
					return fallback;
				}
				return Mathf.Clamp(Mathf.Round(value * 2f) * 0.5f, min, max);
			}
		}

		public static Vector3 NormalizeForPlacement(Vector3 size)
		{
			size = Normalize(size);
			size.x = Mathf.Clamp(Mathf.Round(size.x / Default.x) * Default.x, Default.x, Default.x * 4f);
			size.z = Default.z;
			return size;
		}

		public void Apply(Vector3 requested)
		{
			Vector3 vector = Normalize(requested);
			if (parts == null)
			{
				parts = Array.FindAll(GetComponentsInChildren<Transform>(includeInactive: true), (Transform part) => !MachineRemakes.IsRemadePart(part));
				positions = new Vector3[parts.Length];
				scales = new Vector3[parts.Length];
				activeParts = new bool[parts.Length];
				for (int num = 0; num < parts.Length; num++)
				{
					positions[num] = parts[num].localPosition;
					scales[num] = parts[num].localScale;
					activeParts[num] = parts[num].gameObject.activeSelf;
				}
			}
			if (applied == vector)
			{
				return;
			}
			applied = vector;
			ClearExtraTiles();
			if (vector != NormalizeForPlacement(vector))
			{
				ApplyLegacyFootprint(vector);
				appliedTiles = 0;
				Relayout();
				return;
			}
			int num2 = Mathf.Clamp(Mathf.RoundToInt(vector.x / Default.x), 1, 4);
			float num3 = (float)(-(num2 - 1)) * Default.x * 0.5f;
			for (int num4 = 0; num4 < parts.Length; num4++)
			{
				Transform transform = parts[num4];
				if (!(transform == base.transform) && !(transform.GetComponent<MeshFilter>() == null))
				{
					Vector3 localPosition = positions[num4];
					Vector3 localScale = scales[num4];
					localPosition.x += num3;
					if (transform.name == "Support")
					{
						localPosition.y += (vector.y - 3f) * 0.5f;
						localScale.y += vector.y - 3f;
					}
					else if (transform.name != "Steel foot plate")
					{
						localPosition.y += vector.y - 3f;
					}
					transform.localPosition = localPosition;
					transform.localScale = localScale;
				}
			}
			ConfigureExteriorSupports(base.transform, num3, 0, num2);
			GameObject gameObject = global::RecoveryArt.LoadModel("Automation/Platform");
			for (int num5 = 1; num5 < num2; num5++)
			{
				if (!(gameObject != null))
				{
					break;
				}
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, base.transform, worldPositionStays: false);
				gameObject2.name = $"Platform tile {num5 + 1}";
				gameObject2.transform.localPosition = Vector3.right * (num3 + (float)num5 * Default.x);
				ApplyTileHeight(gameObject2.transform, vector.y);
				ConfigureExteriorSupports(gameObject2.transform, 0f, num5, num2);
				if (preview)
				{
					Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
					for (int num6 = 0; num6 < componentsInChildren.Length; num6++)
					{
						componentsInChildren[num6].enabled = false;
					}
					MonoBehaviour[] componentsInChildren2 = gameObject2.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
					for (int num6 = 0; num6 < componentsInChildren2.Length; num6++)
					{
						componentsInChildren2[num6].enabled = false;
					}
				}
				extraTiles.Add(gameObject2);
			}
			appliedTiles = num2;
			Relayout();
		}

		internal void Relayout()
		{
			if (applied != Vector3.zero)
			{
				MachineRemakes.LayoutPlatform(base.transform, applied, appliedTiles, extraTiles);
			}
		}

		private void ApplyLegacyFootprint(Vector3 size)
		{
			for (int i = 0; i < parts.Length; i++)
			{
				Transform transform = parts[i];
				if (transform == base.transform || transform.GetComponent<MeshFilter>() == null)
				{
					continue;
				}
				transform.gameObject.SetActive(activeParts[i]);
				Vector3 localPosition = positions[i];
				Vector3 localScale = scales[i];
				localPosition.x *= size.x / Default.x;
				localPosition.z *= size.z / Default.z;
				if (transform.name == "Support")
				{
					localPosition.y += (size.y - 3f) * 0.5f;
					localScale.y += size.y - 3f;
				}
				else if (transform.name != "Steel foot plate")
				{
					localPosition.y += size.y - 3f;
				}
				if (transform.name == "Floor")
				{
					localScale.x *= size.x / Default.x;
					localScale.z *= size.z / Default.z;
				}
				else if (transform.name == "Plank seam")
				{
					localScale.z *= size.z / Default.z;
				}
				else if (transform.name == "Edge beam")
				{
					if (localScale.x > localScale.z)
					{
						localScale.x *= size.x / Default.x;
					}
					else
					{
						localScale.z *= size.z / Default.z;
					}
				}
				transform.localPosition = localPosition;
				transform.localScale = localScale;
			}
		}

		private static void ConfigureExteriorSupports(Transform root, float tileCenterX, int tileIndex, int tileCount)
		{
			bool flag = tileCount == 1 || tileIndex == 0;
			bool flag2 = tileCount == 1 || tileIndex == tileCount - 1;
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (!(transform == root))
				{
					switch (transform.name)
					{
					case "Support":
					case "Steel foot plate":
					case "Diagonal brace":
					case "Edge beam":
					{
						bool flag3 = transform.localPosition.x - tileCenterX > 0f;
						transform.gameObject.SetActive(flag3 ? flag2 : flag);
						break;
					}
					}
				}
			}
		}

		private static void ApplyTileHeight(Transform root, float height)
		{
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (!(transform == root) && !(transform.GetComponent<MeshFilter>() == null))
				{
					Vector3 localPosition = transform.localPosition;
					Vector3 localScale = transform.localScale;
					if (transform.name == "Support")
					{
						localPosition.y += (height - Default.y) * 0.5f;
						localScale.y += height - Default.y;
					}
					else if (transform.name != "Steel foot plate")
					{
						localPosition.y += height - Default.y;
					}
					transform.localPosition = localPosition;
					transform.localScale = localScale;
				}
			}
		}

		private void ClearExtraTiles()
		{
			foreach (GameObject extraTile in extraTiles)
			{
				if (extraTile != null)
				{
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(extraTile);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(extraTile);
					}
				}
			}
			extraTiles.Clear();
		}

		private void OnDestroy()
		{
			extraTiles.Clear();
		}
	}
}
