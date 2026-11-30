using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class ConveyorGhostFeedback : MonoBehaviour
	{
		private const int ArrowCount = 4;

		private const float ArrowCyclesPerSecond = 0.34f;

		private static Mesh arrowMesh;

		private static Mesh markerMesh;

		private readonly Transform[] arrows = new Transform[4];

		private Transform marker;

		private Renderer[] renderers;

		private bool hasSnapPoint;

		private bool curved;

		private float curveLength;

		private Vector3 curveStart;

		private Vector3 curveEnd;

		private bool straightPath;

		private Vector3 pathFrom;

		private Vector3 pathTo;

		private Vector3 snapPoint;

		private static Mesh ArrowMesh
		{
			get
			{
				if (arrowMesh != null)
				{
					return arrowMesh;
				}
				arrowMesh = new Mesh
				{
					name = "Conveyor Ghost Direction Arrow"
				};
				arrowMesh.vertices = new Vector3[7]
				{
					new Vector3(-0.085f, 0f, -0.2f),
					new Vector3(0.085f, 0f, -0.2f),
					new Vector3(0.085f, 0f, 0.015f),
					new Vector3(0.205f, 0f, 0.015f),
					new Vector3(0f, 0f, 0.245f),
					new Vector3(-0.205f, 0f, 0.015f),
					new Vector3(-0.085f, 0f, 0.015f)
				};
				arrowMesh.triangles = new int[15]
				{
					0, 2, 1, 0, 6, 2, 6, 4, 2, 6,
					5, 4, 2, 4, 3
				};
				arrowMesh.RecalculateNormals();
				arrowMesh.RecalculateBounds();
				arrowMesh.hideFlags = HideFlags.HideAndDontSave;
				return arrowMesh;
			}
		}

		private static Mesh MarkerMesh
		{
			get
			{
				if (markerMesh != null)
				{
					return markerMesh;
				}
				markerMesh = new Mesh
				{
					name = "Selected Conveyor Seam Flash"
				};
				markerMesh.vertices = new Vector3[4]
				{
					new Vector3(0f, 0f, 0.5f),
					new Vector3(0.5f, 0f, 0f),
					new Vector3(0f, 0f, -0.5f),
					new Vector3(-0.5f, 0f, 0f)
				};
				markerMesh.triangles = new int[6] { 0, 2, 1, 0, 3, 2 };
				markerMesh.RecalculateNormals();
				markerMesh.RecalculateBounds();
				markerMesh.hideFlags = HideFlags.HideAndDontSave;
				return markerMesh;
			}
		}

		public void SetCurve(float length, Vector3 start, Vector3 end)
		{
			curved = true;
			curveLength = length;
			curveStart = start;
			curveEnd = end;
		}

		public void SetPath(Vector3 from, Vector3 to)
		{
			straightPath = true;
			pathFrom = from;
			pathTo = to;
		}

		public void Initialize(Material material)
		{
			for (int i = 0; i < arrows.Length; i++)
			{
				GameObject gameObject = new GameObject($"Direction Arrow {i + 1}");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.localRotation = Quaternion.identity;
				gameObject.AddComponent<MeshFilter>().sharedMesh = ArrowMesh;
				gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
				arrows[i] = gameObject.transform;
			}
			GameObject gameObject2 = new GameObject("Selected Conveyor Snap Point");
			gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject2.AddComponent<MeshFilter>().sharedMesh = MarkerMesh;
			gameObject2.AddComponent<MeshRenderer>().sharedMaterial = material;
			marker = gameObject2.transform;
			marker.gameObject.SetActive(value: false);
			renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
		}

		public void SetValidityMaterial(Material material)
		{
			if (renderers == null)
			{
				renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			}
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].sharedMaterial = material;
				}
			}
		}

		public void RefreshRendererCache()
		{
			renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
		}

		public void SetSelectedSnapPoint(bool selected, Vector3 worldPosition)
		{
			hasSnapPoint = selected;
			snapPoint = worldPosition;
			if (marker != null)
			{
				marker.gameObject.SetActive(selected);
			}
		}

		private void Update()
		{
			RefreshVisuals();
		}

		internal void RefreshVisuals()
		{
			bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
			float num = Mathf.Repeat(Time.unscaledTime * 0.34f, 1f);
			for (int i = 0; i < arrows.Length; i++)
			{
				Transform transform = arrows[i];
				if (!(transform == null))
				{
					float num2 = (reducedMotion ? (((float)i + 0.5f) / (float)arrows.Length) : Mathf.Repeat(num + (float)i / (float)arrows.Length, 1f));
					transform.localPosition = new Vector3(0f, 0.455f, Mathf.Lerp(-2.48f, 2.48f, num2));
					if (curved)
					{
						Vector3 vector = FlexibleConveyorCurve.Tangent(curveLength, curveStart, curveEnd, num2);
						Vector3 normalized = Vector3.ProjectOnPlane(base.transform.InverseTransformDirection(Vector3.up), vector).normalized;
						transform.localPosition = FlexibleConveyorCurve.Point(curveLength, curveStart, curveEnd, num2) + normalized * 0.035f;
						transform.localRotation = Quaternion.LookRotation(vector, normalized);
					}
					else if (straightPath)
					{
						Vector3 vector2 = pathTo - pathFrom;
						Vector3 normalized2 = Vector3.ProjectOnPlane(base.transform.InverseTransformDirection(Vector3.up), vector2).normalized;
						transform.localPosition = Vector3.Lerp(pathFrom, pathTo, num2) + normalized2 * 0.035f;
						transform.localRotation = Quaternion.LookRotation(vector2, normalized2);
					}
					float t = (reducedMotion ? 0.52f : Mathf.Sin(num2 * MathF.PI));
					transform.localScale = Vector3.one * Mathf.Lerp(0.66f, 1f, t);
				}
			}
			if (hasSnapPoint && !(marker == null))
			{
				marker.position = snapPoint + base.transform.up * 0.055f;
				marker.rotation = Quaternion.LookRotation(base.transform.forward, base.transform.up);
				float num3 = (reducedMotion ? 1f : (0.78f + Mathf.Sin(Time.unscaledTime * 12f) * 0.22f));
				marker.localScale = Vector3.one * (0.34f * num3);
			}
		}
	}
}
