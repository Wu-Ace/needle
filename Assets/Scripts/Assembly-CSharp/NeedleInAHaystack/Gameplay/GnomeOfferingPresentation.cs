using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class GnomeOfferingPresentation : MonoBehaviour
	{
		private Vector3 from;

		private Vector3 to;

		private float started;

		private float nextSpark;

		private Transform model;

		internal static void Play(Vector3 from, Vector3 statue)
		{
			GnomeOfferingPresentation gnomeOfferingPresentation = new GameObject("Gnome offering").AddComponent<GnomeOfferingPresentation>();
			gnomeOfferingPresentation.from = from;
			gnomeOfferingPresentation.to = statue + Vector3.up * 4.5f;
			gnomeOfferingPresentation.started = Time.unscaledTime;
			GameObject gameObject = global::RecoveryArt.LoadModel("BuriedFinds/GardenGnome");
			if (gameObject != null)
			{
				gnomeOfferingPresentation.model = new GameObject("Offering visual").transform;
				gnomeOfferingPresentation.model.SetParent(gnomeOfferingPresentation.transform, worldPositionStays: false);
				MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					MeshRenderer component = meshFilter.GetComponent<MeshRenderer>();
					if (!(meshFilter.sharedMesh == null) && !(component == null))
					{
						GameObject obj = new GameObject(meshFilter.name, typeof(MeshFilter), typeof(MeshRenderer));
						obj.transform.SetParent(gnomeOfferingPresentation.model, worldPositionStays: false);
						Matrix4x4 matrix4x = gameObject.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
						obj.transform.localPosition = matrix4x.GetColumn(3);
						obj.transform.localRotation = matrix4x.rotation;
						obj.transform.localScale = matrix4x.lossyScale;
						obj.GetComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;
						MeshRenderer component2 = obj.GetComponent<MeshRenderer>();
						component2.sharedMaterials = component.sharedMaterials;
						component2.shadowCastingMode = ShadowCastingMode.Off;
					}
				}
				Renderer[] componentsInChildren2 = gnomeOfferingPresentation.model.GetComponentsInChildren<Renderer>();
				if (componentsInChildren2.Length != 0)
				{
					Bounds bounds = componentsInChildren2[0].bounds;
					Renderer[] array = componentsInChildren2;
					foreach (Renderer renderer in array)
					{
						bounds.Encapsulate(renderer.bounds);
					}
					gnomeOfferingPresentation.model.localScale *= 0.65f / Mathf.Max(0.01f, bounds.size.y);
				}
			}
			gnomeOfferingPresentation.transform.position = from;
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.GnomeDisplay, from);
			if (GameplayPresentationSettings.ReducedMotion)
			{
				gnomeOfferingPresentation.Finish();
			}
		}

		private void Update()
		{
			float num = Mathf.Clamp01((Time.unscaledTime - started) / 1.1f);
			float num2 = Mathf.SmoothStep(0f, 1f, num);
			base.transform.position = Vector3.Lerp(from, to, num2) + Vector3.up * (Mathf.Sin(num * MathF.PI) * 1.5f);
			base.transform.rotation = Quaternion.Euler(0f, num2 * 360f, Mathf.Sin(num * MathF.PI) * -18f);
			if (Time.unscaledTime >= nextSpark)
			{
				nextSpark = Time.unscaledTime + 0.13f;
				GameplayVfxRouter.Play(GameplayVfxEvent.StrongGripSparkle, base.transform.position, Vector3.up, 0.45f);
			}
			if (num >= 1f)
			{
				Finish();
			}
		}

		private void Finish()
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, to, Vector3.up, 2f);
			GameplayVfxRouter.Play(GameplayVfxEvent.SaleBurst, to, Vector3.up, 2f);
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.CashPaidOut, to);
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}
}
