using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class CraneMarkerPresentation : MonoBehaviour
	{
		private const float SurfaceProbeSeconds = 0.4f;

		private const float LineRange = 70f;

		private static readonly RaycastHit[] SurfaceHits = new RaycastHit[24];

		private HayInventoryWorldItem marker;

		private Transform body;

		private Renderer[] tinted;

		private MaterialPropertyBlock block;

		private uint tintedFor = uint.MaxValue;

		private float nextProbeAt;

		private float surfaceY;

		private bool surfaceKnown;

		private LineRenderer line;

		private Material lineMaterial;

		private void Start()
		{
			marker = GetComponentInParent<HayInventoryWorldItem>();
			body = base.transform.Find("Body");
			Transform transform = base.transform.Find("Body/Flag");
			tinted = ((transform != null) ? transform.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
			block = new MaterialPropertyBlock();
		}

		private void OnDestroy()
		{
			if (lineMaterial != null)
			{
				UnityEngine.Object.Destroy(lineMaterial);
			}
		}

		private void LateUpdate()
		{
			if (marker == null || !marker.IsSpawned || !marker.ToolActive)
			{
				ShowLine(show: false, Vector3.zero, Vector3.zero, Color.clear);
				return;
			}
			uint craneMarkerLink = marker.CraneMarkerLink;
			Color color = CranePolicy.LinkColor(craneMarkerLink);
			if (tintedFor != craneMarkerLink)
			{
				tintedFor = craneMarkerLink;
				Renderer[] array = tinted;
				foreach (Renderer renderer in array)
				{
					if (!(renderer == null))
					{
						renderer.GetPropertyBlock(block);
						block.SetColor("_BaseColor", color);
						block.SetColor("_Color", color);
						renderer.SetPropertyBlock(block);
					}
				}
			}
			base.transform.rotation = Quaternion.Euler(0f, marker.transform.eulerAngles.y, 0f);
			if (marker.Tool == HayTool.CranePickupMarker && body != null)
			{
				FollowSurface();
			}
			CranePresentation cranePresentation = ((craneMarkerLink != 0) ? FindCrane(craneMarkerLink) : null);
			bool show = cranePresentation != null && LocalCares(craneMarkerLink);
			ShowLine(show, ((body != null) ? body.position : base.transform.position) + Vector3.up * 1.4f, (cranePresentation != null) ? (cranePresentation.transform.position + Vector3.up * 3f) : Vector3.zero, color);
		}

		private void FollowSurface()
		{
			if (Time.unscaledTime >= nextProbeAt)
			{
				nextProbeAt = Time.unscaledTime + 0.4f;
				surfaceKnown = TrySurface(out surfaceY);
			}
			if (surfaceKnown)
			{
				Vector3 position = body.position;
				float num = surfaceY;
				position.y = ((Mathf.Abs(position.y - num) > 4f) ? num : Mathf.MoveTowards(position.y, num, 6f * Time.deltaTime));
				body.position = position;
			}
		}

		private bool TrySurface(out float y)
		{
			y = 0f;
			Vector3 position = marker.transform.position;
			HaystackDirector haystackDirector = HaystackDirector.ActiveLocalDirector ?? HaystackDirector.ActiveServerDirector;
			HayHeightfield hayHeightfield = ((haystackDirector != null) ? haystackDirector.PhysicsHay : null);
			if (hayHeightfield != null && hayHeightfield.TryCellAt(position, out var _, out var _))
			{
				y = hayHeightfield.SurfaceHeight(position);
				return float.IsFinite(y);
			}
			Vector3 origin = position + Vector3.up * 40f;
			int num = Physics.RaycastNonAlloc(origin, Vector3.down, SurfaceHits, 120f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				Collider collider = SurfaceHits[i].collider;
				if (!(collider == null) && !collider.transform.IsChildOf(marker.transform) && !(SurfaceHits[i].distance >= num2) && (!(collider.attachedRigidbody != null) || collider.attachedRigidbody.isKinematic) && !(collider.GetComponentInParent<PhysicsPlayerController>() != null))
				{
					num2 = SurfaceHits[i].distance;
				}
			}
			if (!float.IsFinite(num2))
			{
				return false;
			}
			y = origin.y - num2;
			return true;
		}

		private static CranePresentation FindCrane(uint id)
		{
			foreach (CranePresentation item in CranePresentation.Active)
			{
				if (item != null && item.Crane != null && item.Crane.DropId == id)
				{
					return item;
				}
			}
			return null;
		}

		private bool LocalCares(uint link)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			PhysicsPlayerController physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			if (physicsPlayerController == null || (physicsPlayerController.transform.position - base.transform.position).sqrMagnitude > 4900f)
			{
				return false;
			}
			if (HaystackDirector.CraneOperatedBy(physicsPlayerController.OwnerClientId) == link)
			{
				return true;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && CranePolicy.IsMarker(activeLocalDirector.GetEquippedTool(physicsPlayerController.OwnerClientId)))
			{
				return true;
			}
			return physicsPlayerController.GetComponent<HandheldItemController>()?.HoveredPickupItem == marker;
		}

		private void ShowLine(bool show, Vector3 from, Vector3 to, Color colour)
		{
			if (!show)
			{
				if (line != null && line.enabled)
				{
					line.enabled = false;
				}
				return;
			}
			if (line == null)
			{
				GameObject gameObject = new GameObject("Link line");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				line = gameObject.AddComponent<LineRenderer>();
				line.useWorldSpace = true;
				line.positionCount = 2;
				LineRenderer lineRenderer = line;
				float startWidth = (line.endWidth = 0.08f);
				lineRenderer.startWidth = startWidth;
				line.numCapVertices = 2;
				line.shadowCastingMode = ShadowCastingMode.Off;
				line.receiveShadows = false;
				Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
				if (shader != null)
				{
					line.sharedMaterial = (lineMaterial = new Material(shader));
				}
			}
			line.enabled = true;
			if (lineMaterial != null)
			{
				lineMaterial.color = colour;
			}
			line.SetPosition(0, from);
			line.SetPosition(1, to);
		}
	}
}
