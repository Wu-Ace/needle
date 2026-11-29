using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class SkinToolPreview : MonoBehaviour, IDragHandler, IEventSystemHandler
	{
		private GameObject world;

		private GameObject model;

		private Transform turntable;

		private Camera cameraView;

		private RawImage image;

		private RenderTexture texture;

		private ToolSkinPresentation finish;

		private SkinTarget target;

		public void Show(SkinTarget next, uint style)
		{
			if (model == null || target != next)
			{
				Clear();
				target = next;
				image = GetComponent<RawImage>();
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector == null)
				{
					return;
				}
				world = new GameObject("Skin tool preview world")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				world.transform.position = new Vector3(0f, -350f, 0f);
				model = activeLocalDirector.CreateSkinToolPreview(target);
				model.transform.SetParent(world.transform, worldPositionStays: false);
				Collider[] componentsInChildren = model.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				Rigidbody[] componentsInChildren2 = model.GetComponentsInChildren<Rigidbody>(includeInactive: true);
				foreach (Rigidbody obj in componentsInChildren2)
				{
					obj.isKinematic = true;
					obj.detectCollisions = false;
				}
				AudioSource[] componentsInChildren3 = model.GetComponentsInChildren<AudioSource>(includeInactive: true);
				for (int i = 0; i < componentsInChildren3.Length; i++)
				{
					componentsInChildren3[i].enabled = false;
				}
				ParticleSystem[] componentsInChildren4 = model.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				for (int i = 0; i < componentsInChildren4.Length; i++)
				{
					componentsInChildren4[i].gameObject.SetActive(value: false);
				}
				Transform[] componentsInChildren5 = model.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < componentsInChildren5.Length; i++)
				{
					componentsInChildren5[i].gameObject.layer = 27;
				}
				model.transform.localRotation = Quaternion.Euler(15f, -30f, -25f);
				if (target == SkinTarget.MetalDetector)
				{
					model.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.forward) * model.transform.localRotation;
				}
				Renderer[] componentsInChildren6 = model.GetComponentsInChildren<Renderer>();
				Bounds bounds = new Bounds(model.transform.position, Vector3.zero);
				bool flag = true;
				Renderer[] array = componentsInChildren6;
				foreach (Renderer renderer in array)
				{
					if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
					{
						if (flag)
						{
							bounds = renderer.bounds;
							flag = false;
						}
						else
						{
							bounds.Encapsulate(renderer.bounds);
						}
					}
				}
				float num = 3.7f / Mathf.Max(0.1f, Mathf.Max(bounds.size.x, bounds.size.y));
				model.transform.localScale *= num;
				model.transform.position = world.transform.position + (model.transform.position - bounds.center) * num;
				turntable = new GameObject("Skin preview turntable").transform;
				turntable.SetParent(world.transform, worldPositionStays: false);
				model.transform.SetParent(turntable, worldPositionStays: true);
				finish = SkinPresentation.Attach(model, target);
				GameObject gameObject = new GameObject("Skin tool preview camera");
				gameObject.transform.SetParent(world.transform, worldPositionStays: false);
				gameObject.transform.localPosition = new Vector3(0f, 0f, -7f);
				cameraView = gameObject.AddComponent<Camera>();
				cameraView.enabled = false;
				cameraView.orthographic = true;
				cameraView.orthographicSize = 2.4f;
				cameraView.nearClipPlane = 0.03f;
				cameraView.farClipPlane = 25f;
				cameraView.cullingMask = 134217728;
				cameraView.clearFlags = CameraClearFlags.Color;
				cameraView.backgroundColor = new Color(0.04f, 0.065f, 0.08f, 0f);
				cameraView.allowHDR = true;
				cameraView.allowMSAA = true;
				float num2 = Mathf.Max(0.1f, image.rectTransform.rect.width / Mathf.Max(1f, image.rectTransform.rect.height));
				int width = Mathf.Clamp(Mathf.RoundToInt(768f * num2), 256, 1536);
				texture = new RenderTexture(width, 768, 24, RenderTextureFormat.ARGB32)
				{
					name = "Skin tool preview",
					antiAliasing = 4
				};
				texture.Create();
				cameraView.targetTexture = texture;
				cameraView.aspect = num2;
				image.texture = texture;
				image.enabled = true;
				AddLight(new Vector3(-3f, 4f, -4f), new Color(1f, 0.91f, 0.75f), 2f);
				AddLight(new Vector3(4f, 1f, -2f), new Color(0.65f, 0.82f, 1f), 1.4f);
			}
			finish?.Apply(style);
		}

		private void AddLight(Vector3 position, Color color, float intensity)
		{
			GameObject obj = new GameObject("Skin preview light");
			obj.transform.SetParent(world.transform, worldPositionStays: false);
			obj.transform.localPosition = position;
			Light light = obj.AddComponent<Light>();
			light.type = LightType.Point;
			light.range = 12f;
			light.intensity = intensity;
			light.color = color;
			light.cullingMask = 134217728;
			light.shadows = LightShadows.None;
		}

		public void OnDrag(PointerEventData data)
		{
			if (turntable != null)
			{
				turntable.Rotate(Vector3.up, (0f - data.delta.x) * 0.35f, Space.World);
			}
		}

		private void LateUpdate()
		{
			if (cameraView != null && base.isActiveAndEnabled)
			{
				cameraView.Render();
			}
		}

		private void OnDisable()
		{
			Clear();
		}

		private void OnDestroy()
		{
			Clear();
		}

		private void Clear()
		{
			if (image != null)
			{
				image.texture = null;
				image.enabled = false;
			}
			if (world != null)
			{
				Object.Destroy(world);
			}
			if (texture != null)
			{
				texture.Release();
				Object.Destroy(texture);
			}
			world = null;
			model = null;
			texture = null;
			cameraView = null;
			finish = null;
		}
	}
}
