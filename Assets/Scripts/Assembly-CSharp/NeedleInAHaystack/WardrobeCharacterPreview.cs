using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class WardrobeCharacterPreview : MonoBehaviour, IPointerDownHandler, IEventSystemHandler, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerUpHandler
	{
		private const int PreviewLayer = 27;

		private const int MinimumTextureSize = 256;

		private const int MaximumTextureSize = 1024;

		private const int PreviewGridWidth = 64;

		private const int PreviewGridSlots = 4096;

		private const float PreviewGridSpacing = 24f;

		private const float HoverColliderRefreshInterval = 1f / 12f;

		private static readonly Vector3 PreviewWorldOrigin = new Vector3(-756f, -128f, -756f);

		private static readonly int TopColorId = Shader.PropertyToID("_CrewTopColor");

		private static readonly int PantsColorId = Shader.PropertyToID("_CrewPantsColor");

		private static readonly int HelmetColorId = Shader.PropertyToID("_CrewHelmetColor");

		private static readonly int GlovesColorId = Shader.PropertyToID("_CrewGlovesColor");

		private static readonly int BootsColorId = Shader.PropertyToID("_CrewBootsColor");

		private static readonly int AccentColorId = Shader.PropertyToID("_CrewAccentColor");

		private static readonly int FaceEyeOffsetId = Shader.PropertyToID("_CrewFaceEyeOffset");

		private static readonly int FaceMouthOpenId = Shader.PropertyToID("_CrewFaceMouthOpen");

		private static readonly int FaceSpeakingId = Shader.PropertyToID("_CrewFaceSpeaking");

		[SerializeField]
		private RawImage display;

		[SerializeField]
		[Range(0.5f, 2f)]
		private float framingPadding = 1.13f;

		[SerializeField]
		[Range(0.05f, 1f)]
		private float dragDegreesPerPixel = 0.28f;

		private CrewSuitColor source;

		private SkinTarget? previewSkinTarget;

		private uint previewSkinStyle;

		private SkinnedMeshRenderer sourceRenderer;

		private GameObject previewWorld;

		private Transform modelPivot;

		private MeshFilter previewFilter;

		private MeshRenderer previewRenderer;

		private MeshRenderer previewHair;

		private MaterialPropertyBlock previewHairProperties;

		private static readonly int HairFaceEnabledId = Shader.PropertyToID("_CrewFaceEnabled");

		private static readonly int HairPartOverrideId = Shader.PropertyToID("_CrewPartOverride");

		private MeshRenderer previewOutlineRenderer;

		private MeshFilter previewOutlineFilter;

		private Material previewOutlineMaterial;

		private MeshCollider previewCollider;

		private GameObject previewAnimationRoot;

		private Animator previewAnimator;

		private SkinnedMeshRenderer previewAnimatedRenderer;

		private AnimationClip previewIdleClip;

		private Camera previewCamera;

		private RenderTexture renderTexture;

		private Mesh bakedMesh;

		private Mesh clickableMesh;

		private Mesh previewOutlineMesh;

		private MaterialPropertyBlock sourceProperties;

		private Color lastTopColor;

		private Color lastPantsColor;

		private Color lastHelmetColor;

		private Color lastGlovesColor;

		private Color lastBootsColor;

		private Color lastAccentColor;

		private Vector4 lastEyeOffset = new Vector4(float.NaN, 0f, 0f, 0f);

		private float lastMouthOpen = float.NaN;

		private float lastSpeaking = float.NaN;

		private CrewAppearancePart selectedPart;

		private CrewAppearancePart? hoveredPart;

		private bool renderRequested;

		private bool dragging;

		private float dragDistance;

		private float idleAnimationTime;

		private float previewIdleStartedAt;

		private float nextHoverColliderRefreshAt;

		private float clickablePoseTime = float.NaN;

		private Outline frameOutline;

		private Vector3 previewRigRootLocalPosition;

		private Quaternion previewRigRootLocalRotation;

		private Vector3 previewRigRootLocalScale;

		private Transform previewModel;

		private Vector3 previewModelAnchorCenter;

		private Transform previewHead;

		private Transform previewLeftFoot;

		private Transform previewRightFoot;

		public CrewAppearancePart SelectedPart => selectedPart;

		public CrewAppearancePart? HoveredPart => hoveredPart;

		public bool HasSource => source != null;

		public bool IsReady
		{
			get
			{
				if (sourceRenderer != null && previewCollider != null)
				{
					return previewCamera != null;
				}
				return false;
			}
		}

		public bool HasAnimatedIdle
		{
			get
			{
				if (previewAnimatedRenderer != null)
				{
					return previewIdleClip != null;
				}
				return false;
			}
		}

		public event Action<CrewAppearancePart> PartSelected;

		public event Action<CrewAppearancePart?> PartHovered;

		public void SetSkinPreview(SkinTarget? target, uint style)
		{
			previewSkinTarget = target;
			previewSkinStyle = style;
			SyncAppearanceAndRender();
		}

		private void ApplySkinPreview()
		{
			if (previewSkinTarget.HasValue && !(source == null))
			{
				SkinLoadout skins = source.CurrentAppearance.Skins;
				skins.Set(previewSkinTarget.Value, previewSkinStyle);
				SkinPresentation.ApplyCrew(sourceProperties, skins);
			}
		}

		private void Awake()
		{
			EnsureInitialized();
		}

		private void OnEnable()
		{
			renderRequested = true;
		}

		private void OnDisable()
		{
			if (source != null || previewWorld != null)
			{
				ClearSource();
			}
			else
			{
				SetHoveredPart(null);
			}
		}

		private void LateUpdate()
		{
			if (base.isActiveAndEnabled && !(sourceRenderer == null) && !(previewRenderer == null))
			{
				sourceRenderer.GetPropertyBlock(sourceProperties);
				ApplySkinPreview();
				Color color = sourceProperties.GetColor(TopColorId);
				Color color2 = sourceProperties.GetColor(PantsColorId);
				Color color3 = sourceProperties.GetColor(HelmetColorId);
				Color color4 = sourceProperties.GetColor(GlovesColorId);
				Color color5 = sourceProperties.GetColor(BootsColorId);
				Color color6 = sourceProperties.GetColor(AccentColorId);
				Vector4 vector = sourceProperties.GetVector(FaceEyeOffsetId);
				float num = sourceProperties.GetFloat(FaceMouthOpenId);
				float num2 = sourceProperties.GetFloat(FaceSpeakingId);
				bool num3 = color != lastTopColor || color2 != lastPantsColor || color3 != lastHelmetColor || color4 != lastGlovesColor || color5 != lastBootsColor || color6 != lastAccentColor;
				bool flag = (vector - lastEyeOffset).sqrMagnitude > 2E-06f || Mathf.Abs(num - lastMouthOpen) > 0.002f || Mathf.Abs(num2 - lastSpeaking) > 0.002f;
				if (num3 | flag)
				{
					lastTopColor = color;
					lastPantsColor = color2;
					lastHelmetColor = color3;
					lastGlovesColor = color4;
					lastBootsColor = color5;
					lastAccentColor = color6;
					lastEyeOffset = vector;
					lastMouthOpen = num;
					lastSpeaking = num2;
					previewRenderer.SetPropertyBlock(sourceProperties);
					SyncPreviewHair();
					renderRequested = true;
				}
				float num4 = Gamepad.current?.rightStick.ReadValue().x ?? 0f;
				if (modelPivot != null && Mathf.Abs(num4) > 0.2f)
				{
					modelPivot.Rotate(Vector3.up, (0f - num4) * 200f * Time.unscaledDeltaTime, Space.Self);
					renderRequested = true;
				}
				if (HasAnimatedIdle)
				{
					SampleIdlePreview(Time.unscaledTime - previewIdleStartedAt);
					renderRequested = true;
				}
				if (renderRequested && !(previewCamera == null) && !(renderTexture == null))
				{
					RenderRequestedFrame();
				}
			}
		}

		public void Configure(RawImage targetDisplay)
		{
			display = targetDisplay;
			EnsureInitialized();
		}

		public void SetSource(CrewSuitColor target)
		{
			EnsureInitialized();
			if (source == target && IsReady)
			{
				SyncAppearanceAndRender();
				return;
			}
			if (source != null)
			{
				source.AppearanceChanged -= HandleAppearanceChanged;
			}
			source = target;
			sourceRenderer = FindBodyRenderer(target);
			if (source != null)
			{
				source.AppearanceChanged += HandleAppearanceChanged;
			}
			DestroyPreviewWorld();
			if (sourceRenderer == null)
			{
				if (display != null)
				{
					display.texture = null;
					display.enabled = false;
				}
			}
			else
			{
				BuildPreviewWorld();
				SyncAppearanceAndRender();
			}
		}

		public void SetSelectedPart(CrewAppearancePart part)
		{
			selectedPart = NormalizePart(part);
			UpdateFrameFeedback();
		}

		public bool RenderNow()
		{
			if (!IsReady || renderTexture == null)
			{
				return false;
			}
			SyncAppearanceAndRender();
			RenderRequestedFrame();
			return true;
		}

		public bool TryGetPartAtViewport(Vector2 viewport, out CrewAppearancePart part)
		{
			part = CrewAppearancePart.Top;
			if (!IsReady || clickableMesh == null || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
			{
				return false;
			}
			RefreshClickablePose(force: false);
			Ray ray = previewCamera.ViewportPointToRay(viewport);
			if (!previewCollider.Raycast(ray, out var hitInfo, 30f))
			{
				return false;
			}
			if (!CrewSuitColor.TryDecodeAuthoredPart(clickableMesh, hitInfo.triangleIndex, out part))
			{
				return false;
			}
			part = NormalizePart(part);
			return true;
		}

		public void ClearSource()
		{
			if (source != null)
			{
				source.AppearanceChanged -= HandleAppearanceChanged;
			}
			source = null;
			sourceRenderer = null;
			SetHoveredPart(null);
			DestroyPreviewWorld();
		}

		public void OnPointerClick(PointerEventData eventData)
		{
		}

		public void SelectPartFromControl(CrewAppearancePart part)
		{
			SetSelectedPart(part);
			PartSelected?.Invoke(part);
		}

		public void OnPointerDown(PointerEventData eventData)
		{
			dragDistance = 0f;
		}

		public void OnPointerMove(PointerEventData eventData)
		{
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			SetHoveredPart(null);
		}

		public void OnBeginDrag(PointerEventData eventData)
		{
			dragDistance = 0f;
			SetHoveredPart(null);
			dragging = eventData.button == PointerEventData.InputButton.Left || eventData.button == PointerEventData.InputButton.Right;
		}

		public void OnDrag(PointerEventData eventData)
		{
			if (!(modelPivot == null) && dragging)
			{
				dragDistance += eventData.delta.magnitude;
				modelPivot.Rotate(Vector3.up, (0f - eventData.delta.x) * dragDegreesPerPixel, Space.Self);
				renderRequested = true;
			}
		}

		public void OnEndDrag(PointerEventData eventData)
		{
			dragging = false;
			renderRequested = true;
		}

		public void OnPointerUp(PointerEventData eventData)
		{
		}

		private void HandleAppearanceChanged()
		{
			SyncAppearanceAndRender();
		}

		private void EnsureInitialized()
		{
			if (display == null)
			{
				display = GetComponent<RawImage>();
			}
			frameOutline = ((display != null) ? display.GetComponent<Outline>() : null);
			if (sourceProperties == null)
			{
				sourceProperties = new MaterialPropertyBlock();
			}
		}

		private void SyncAppearanceAndRender()
		{
			if (!(sourceRenderer == null) && !(previewRenderer == null))
			{
				if (previewRenderer.sharedMaterial != sourceRenderer.sharedMaterial)
				{
					previewRenderer.sharedMaterial = sourceRenderer.sharedMaterial;
				}
				sourceRenderer.GetPropertyBlock(sourceProperties);
				ApplySkinPreview();
				previewRenderer.SetPropertyBlock(sourceProperties);
				SyncPreviewHair();
				lastTopColor = sourceProperties.GetColor(TopColorId);
				lastPantsColor = sourceProperties.GetColor(PantsColorId);
				lastHelmetColor = sourceProperties.GetColor(HelmetColorId);
				lastGlovesColor = sourceProperties.GetColor(GlovesColorId);
				lastBootsColor = sourceProperties.GetColor(BootsColorId);
				lastAccentColor = sourceProperties.GetColor(AccentColorId);
				lastEyeOffset = sourceProperties.GetVector(FaceEyeOffsetId);
				lastMouthOpen = sourceProperties.GetFloat(FaceMouthOpenId);
				lastSpeaking = sourceProperties.GetFloat(FaceSpeakingId);
				renderRequested = true;
			}
		}

		private void RenderRequestedFrame()
		{
			if (!(previewCamera == null) && !(renderTexture == null))
			{
				renderRequested = false;
				previewCamera.Render();
			}
		}

		private void BuildPreviewWorld()
		{
			previewWorld = new GameObject("Wardrobe Preview World")
			{
				hideFlags = HideFlags.HideAndDontSave,
				layer = 27
			};
			previewWorld.transform.position = CalculatePreviewWorldOrigin(GetInstanceID());
			bakedMesh = new Mesh
			{
				name = "Wardrobe Preview Baked Crew",
				hideFlags = HideFlags.HideAndDontSave
			};
			clickableMesh = new Mesh
			{
				name = "Wardrobe Preview Clickable Crew",
				hideFlags = HideFlags.HideAndDontSave
			};
			BuildPreviewAnimationRig();
			if (HasAnimatedIdle)
			{
				SampleIdlePreview(0f);
				previewAnimatedRenderer.BakeMesh(clickableMesh, useScale: true);
				clickablePoseTime = idleAnimationTime;
			}
			else
			{
				sourceRenderer.BakeMesh(bakedMesh, useScale: true);
				sourceRenderer.BakeMesh(clickableMesh, useScale: true);
			}
			if (bakedMesh.vertexCount == 0)
			{
				DestroyPreviewWorld();
				return;
			}
			modelPivot = new GameObject("Crew Model Pivot").transform;
			modelPivot.gameObject.hideFlags = HideFlags.HideAndDontSave;
			modelPivot.gameObject.layer = 27;
			modelPivot.SetParent(previewWorld.transform, worldPositionStays: false);
			GameObject gameObject = new GameObject("Clickable Crew Character")
			{
				hideFlags = HideFlags.HideAndDontSave,
				layer = 27
			};
			gameObject.transform.SetParent(modelPivot, worldPositionStays: false);
			previewModel = gameObject.transform;
			previewModelAnchorCenter = bakedMesh.bounds.center;
			ApplyUprightPreviewPose();
			previewFilter = gameObject.AddComponent<MeshFilter>();
			previewFilter.sharedMesh = bakedMesh;
			previewRenderer = gameObject.AddComponent<MeshRenderer>();
			previewRenderer.sharedMaterial = sourceRenderer.sharedMaterial;
			previewRenderer.shadowCastingMode = ShadowCastingMode.On;
			previewRenderer.receiveShadows = true;
			previewCollider = gameObject.AddComponent<MeshCollider>();
			previewCollider.sharedMesh = clickableMesh;
			Shader shader = Shader.Find("Hidden/NeedleInAHaystack/WardrobePartOutline");
			if (shader != null)
			{
				previewOutlineMaterial = new Material(shader)
				{
					name = "Wardrobe Hover Part Rim",
					hideFlags = HideFlags.HideAndDontSave
				};
				previewOutlineMaterial.SetColor("_OutlineColor", Color.white);
				GameObject gameObject2 = new GameObject("Hovered Part White Outline")
				{
					hideFlags = HideFlags.HideAndDontSave,
					layer = 27
				};
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				MeshFilter meshFilter = (previewOutlineFilter = gameObject2.AddComponent<MeshFilter>());
				previewOutlineMesh = new Mesh
				{
					name = "Wardrobe Selected Part Silhouette",
					hideFlags = HideFlags.HideAndDontSave
				};
				CopyOutlinePoseFromBakedMesh();
				meshFilter.sharedMesh = previewOutlineMesh;
				previewOutlineRenderer = gameObject2.AddComponent<MeshRenderer>();
				previewOutlineRenderer.sharedMaterial = previewOutlineMaterial;
				previewOutlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
				previewOutlineRenderer.receiveShadows = false;
				previewOutlineRenderer.enabled = false;
			}
			float num = Mathf.Max(0.01f, bakedMesh.bounds.size.y);
			Mathf.Max(0.01f, bakedMesh.bounds.size.x);
			float num2 = 3.8f;
			modelPivot.localScale = Vector3.one * (num2 / num);
			GameObject gameObject3 = new GameObject("Wardrobe Preview Camera")
			{
				hideFlags = HideFlags.HideAndDontSave,
				layer = 27
			};
			gameObject3.transform.SetParent(previewWorld.transform, worldPositionStays: false);
			previewCamera = gameObject3.AddComponent<Camera>();
			previewCamera.enabled = false;
			previewCamera.orthographic = true;
			previewCamera.orthographicSize = num2 * 0.5f * framingPadding;
			previewCamera.nearClipPlane = 0.05f;
			previewCamera.farClipPlane = 20f;
			previewCamera.clearFlags = CameraClearFlags.Color;
			previewCamera.backgroundColor = new Color(0.035f, 0.045f, 0.055f, 0f);
			previewCamera.cullingMask = 134217728;
			previewCamera.allowHDR = true;
			previewCamera.allowMSAA = true;
			gameObject3.transform.localPosition = new Vector3(0f, 0f, 6f);
			gameObject3.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			AddPreviewLight("Wardrobe Key Light", new Vector3(-3.5f, 4.5f, 4f), 1.25f, 7f);
			AddPreviewLight("Wardrobe Fill Light", new Vector3(4f, 1.5f, 3f), 0.62f, 8f);
			AddPreviewLight("Wardrobe Rim Light", new Vector3(0f, 4f, -3.5f), 0.8f, 7f);
			EnsureRenderTexture();
		}

		private void BuildPreviewAnimationRig()
		{
			// First-person presentation: use the existing static BakeMesh fallback.
		}

		private void SampleIdlePreview(float unscaledTime)
		{
			if (HasAnimatedIdle && !(bakedMesh == null))
			{
				float length = Mathf.Max(0.01f, previewIdleClip.length);
				idleAnimationTime = Mathf.Repeat(unscaledTime, length);
				previewIdleClip.SampleAnimation(previewAnimationRoot, idleAnimationTime);
				previewAnimationRoot.transform.SetLocalPositionAndRotation(previewRigRootLocalPosition, previewRigRootLocalRotation);
				previewAnimationRoot.transform.localScale = previewRigRootLocalScale;
				previewAnimatedRenderer.BakeMesh(bakedMesh, useScale: true);
				ApplyUprightPreviewPose();
				CopyOutlinePoseFromBakedMesh();
				PlacePreviewHair();
			}
		}

		private void SyncPreviewHair()
		{
			if (!(source != null) || source.CurrentAppearance.Hair != CrewHairStyle.Long || previewModel == null)
			{
				if (previewHair != null && previewHair.gameObject.activeSelf)
				{
					previewHair.gameObject.SetActive(value: false);
				}
				return;
			}
			SkinnedMeshRenderer skinnedMeshRenderer = ((previewAnimatedRenderer != null) ? previewAnimatedRenderer : sourceRenderer);
			Transform transform = ((skinnedMeshRenderer != null) ? CrewLongHair.FindHead(skinnedMeshRenderer) : null);
			Mesh mesh = ((transform != null) ? CrewLongHair.MeshFor(skinnedMeshRenderer, transform) : null);
			if (!(mesh == null))
			{
				if (previewHair == null)
				{
					GameObject gameObject = new GameObject("Wardrobe Preview Long Hair")
					{
						hideFlags = HideFlags.HideAndDontSave,
						layer = 27
					};
					gameObject.transform.SetParent(previewModel, worldPositionStays: false);
					gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
					previewHair = gameObject.AddComponent<MeshRenderer>();
					previewHair.shadowCastingMode = ShadowCastingMode.On;
					previewHair.receiveShadows = true;
				}
				if (!previewHair.gameObject.activeSelf)
				{
					previewHair.gameObject.SetActive(value: true);
				}
				previewHair.sharedMaterial = sourceRenderer.sharedMaterial;
				if (previewHairProperties == null)
				{
					previewHairProperties = new MaterialPropertyBlock();
				}
				previewHairProperties.Clear();
				previewRenderer.GetPropertyBlock(previewHairProperties);
				previewHairProperties.SetFloat(HairFaceEnabledId, 0f);
				previewHairProperties.SetFloat(HairPartOverrideId, 0f);
				previewHair.SetPropertyBlock(previewHairProperties);
				PlacePreviewHair();
			}
		}

		private void PlacePreviewHair()
		{
			if (!(previewHair == null) && previewHair.gameObject.activeSelf)
			{
				SkinnedMeshRenderer skinnedMeshRenderer = ((previewAnimatedRenderer != null) ? previewAnimatedRenderer : sourceRenderer);
				Transform transform = ((skinnedMeshRenderer != null) ? CrewLongHair.FindHead(skinnedMeshRenderer) : null);
				if (!(transform == null))
				{
					Matrix4x4 matrix4x = skinnedMeshRenderer.transform.worldToLocalMatrix * transform.localToWorldMatrix;
					previewHair.transform.SetLocalPositionAndRotation(matrix4x.GetColumn(3), matrix4x.rotation);
					previewHair.transform.localScale = matrix4x.lossyScale;
				}
			}
		}

		private void ApplyUprightPreviewPose()
		{
			if (previewModel == null || bakedMesh == null)
			{
				return;
			}
			Quaternion quaternion = Quaternion.identity;
			if (previewAnimationRoot != null && previewHead != null && previewLeftFoot != null && previewRightFoot != null)
			{
				Vector3 vector = (previewLeftFoot.position + previewRightFoot.position) * 0.5f;
				Vector3 direction = previewHead.position - vector;
				Vector3 vector2 = previewAnimationRoot.transform.InverseTransformDirection(direction);
				if (vector2.sqrMagnitude > 1E-06f)
				{
					quaternion = Quaternion.FromToRotation(vector2.normalized, Vector3.up);
					quaternion = Quaternion.RotateTowards(Quaternion.identity, quaternion, 6f);
				}
			}
			previewModel.localRotation = quaternion;
			previewModel.localPosition = -(quaternion * previewModelAnchorCenter);
		}

		private static AnimationClip FindIdleClip(RuntimeAnimatorController controller)
		{
			AnimationClip[] array = ((controller != null) ? controller.animationClips : null);
			if (array == null)
			{
				return null;
			}
			foreach (AnimationClip animationClip in array)
			{
				if (animationClip != null && animationClip.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 && animationClip.name.IndexOf("crouch", StringComparison.OrdinalIgnoreCase) < 0)
				{
					return animationClip;
				}
			}
			return null;
		}

		private static void DisablePreviewRigRuntimeComponents(GameObject root, Animator retainedAnimator)
		{
			Component[] componentsInChildren = root.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren)
			{
				if (!(component == null) && !(component is Transform) && !(component == retainedAnimator) && !(component is SkinnedMeshRenderer))
				{
					if (component is Behaviour behaviour)
					{
						behaviour.enabled = false;
					}
					if (component is Collider collider)
					{
						collider.enabled = false;
					}
					if (component is Rigidbody rigidbody)
					{
						rigidbody.detectCollisions = false;
						rigidbody.isKinematic = true;
						rigidbody.interpolation = RigidbodyInterpolation.None;
					}
				}
			}
		}

		private static void SetLayerRecursively(GameObject root, int layer)
		{
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.layer = layer;
				componentsInChildren[i].gameObject.hideFlags = HideFlags.HideAndDontSave;
			}
		}

		private void AddPreviewLight(string lightName, Vector3 localPosition, float intensity, float range)
		{
			GameObject obj = new GameObject(lightName);
			obj.hideFlags = HideFlags.HideAndDontSave;
			obj.layer = 27;
			obj.transform.SetParent(previewWorld.transform, worldPositionStays: false);
			obj.transform.localPosition = localPosition;
			Light light = obj.AddComponent<Light>();
			light.type = LightType.Point;
			light.color = (lightName.Contains("Fill") ? new Color(0.6f, 0.78f, 1f) : new Color(1f, 0.87f, 0.7f));
			light.intensity = intensity;
			light.range = range;
			light.shadows = LightShadows.None;
			light.cullingMask = 134217728;
		}

		private void EnsureRenderTexture()
		{
			if (!(display == null) && !(previewCamera == null))
			{
				Rect rect = display.rectTransform.rect;
				int num = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(rect.width)), 256, 1024);
				int num2 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(rect.height)), 256, 1024);
				if (num <= 0 || num2 <= 0)
				{
					num = 560;
					num2 = 650;
				}
				if (!(renderTexture != null) || renderTexture.width != num || renderTexture.height != num2)
				{
					ReleaseRenderTexture();
					renderTexture = new RenderTexture(num, num2, 24, RenderTextureFormat.ARGB32)
					{
						name = "Wardrobe Character Preview",
						antiAliasing = 4,
						hideFlags = HideFlags.HideAndDontSave
					};
					renderTexture.Create();
					previewCamera.targetTexture = renderTexture;
					previewCamera.aspect = (float)num / (float)num2;
					display.texture = renderTexture;
					display.enabled = true;
					renderRequested = true;
				}
			}
		}

		private bool TryPickPart(Vector2 screenPoint, Camera eventCamera, bool forceColliderRefresh, out CrewAppearancePart part)
		{
			part = CrewAppearancePart.Top;
			if (!IsReady || display == null || clickableMesh == null)
			{
				return false;
			}
			RefreshClickablePose(forceColliderRefresh);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(display.rectTransform, screenPoint, eventCamera, out var localPoint))
			{
				return false;
			}
			Rect rect = display.rectTransform.rect;
			if (!rect.Contains(localPoint) || rect.width <= 0f || rect.height <= 0f)
			{
				return false;
			}
			Vector2 viewport = new Vector2(Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x), Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y));
			return TryGetPartAtViewport(viewport, out part);
		}

		private void RefreshClickablePose(bool force)
		{
			if (HasAnimatedIdle && !(clickableMesh == null) && !(previewCollider == null) && (force || !(Time.unscaledTime < nextHoverColliderRefreshAt)) && (force || !(Mathf.Abs(clickablePoseTime - idleAnimationTime) < 0.0001f)))
			{
				previewAnimatedRenderer.BakeMesh(clickableMesh, useScale: true);
				previewCollider.sharedMesh = null;
				previewCollider.sharedMesh = clickableMesh;
				clickablePoseTime = idleAnimationTime;
				nextHoverColliderRefreshAt = Time.unscaledTime + 1f / 12f;
			}
		}

		private static CrewAppearancePart NormalizePart(CrewAppearancePart part)
		{
			if (part != CrewAppearancePart.Pants)
			{
				return part;
			}
			return CrewAppearancePart.Top;
		}

		internal static Vector3 CalculatePreviewWorldOrigin(int instanceId)
		{
			int num = (instanceId & 0x7FFFFFFF) % 4096;
			return PreviewWorldOrigin + new Vector3((float)(num % 64) * 24f, 0f, (float)(num / 64) * 24f);
		}

		private void SetHoveredPart(CrewAppearancePart? part)
		{
			if (hoveredPart != part)
			{
				hoveredPart = part;
				UpdateFrameFeedback();
				PartHovered?.Invoke(part);
			}
		}

		private void UpdateFrameFeedback()
		{
			if (frameOutline != null)
			{
				frameOutline.enabled = false;
			}
			if (previewOutlineRenderer != null && previewOutlineMaterial != null)
			{
				previewOutlineMaterial.SetColor("_OutlineColor", Color.white);
				RebuildHoveredPartSilhouette();
				previewOutlineRenderer.enabled = hoveredPart.HasValue;
				renderRequested = true;
			}
		}

		private void RebuildHoveredPartSilhouette()
		{
			if (previewOutlineMesh == null || bakedMesh == null)
			{
				return;
			}
			if (!hoveredPart.HasValue)
			{
				previewOutlineMesh.triangles = Array.Empty<int>();
				return;
			}
			CrewAppearancePart crewAppearancePart = NormalizePart(hoveredPart.Value);
			int[] triangles = bakedMesh.triangles;
			Color32[] colors = bakedMesh.colors32;
			if (colors == null || colors.Length != bakedMesh.vertexCount)
			{
				previewOutlineMesh.triangles = Array.Empty<int>();
				return;
			}
			List<int> list = new List<int>(triangles.Length / 3);
			for (int i = 0; i + 2 < triangles.Length; i += 3)
			{
				int num = triangles[i];
				int num2 = triangles[i + 1];
				int num3 = triangles[i + 2];
				if (num >= 0 && num2 >= 0 && num3 >= 0 && num < colors.Length && num2 < colors.Length && num3 < colors.Length && colors[num].r == colors[num2].r && colors[num].r == colors[num3].r && NormalizePart(CrewSuitColor.DecodeAuthoredPartColor(colors[num])) == crewAppearancePart)
				{
					list.Add(num);
					list.Add(num2);
					list.Add(num3);
				}
			}
			previewOutlineMesh.triangles = list.ToArray();
			previewOutlineMesh.bounds = bakedMesh.bounds;
		}

		private void CopyOutlinePoseFromBakedMesh()
		{
			if (!(previewOutlineMesh == null) && !(bakedMesh == null) && bakedMesh.vertexCount != 0)
			{
				previewOutlineMesh.vertices = bakedMesh.vertices;
				previewOutlineMesh.normals = bakedMesh.normals;
				previewOutlineMesh.bounds = bakedMesh.bounds;
			}
		}

		private static SkinnedMeshRenderer FindBodyRenderer(CrewSuitColor suit)
		{
			if (suit == null)
			{
				return null;
			}
			SkinnedMeshRenderer[] componentsInChildren = suit.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
			{
				if (skinnedMeshRenderer != null && skinnedMeshRenderer.gameObject.name == "Crew Body")
				{
					return skinnedMeshRenderer;
				}
			}
			return null;
		}

		private void OnDestroy()
		{
			if (source != null)
			{
				source.AppearanceChanged -= HandleAppearanceChanged;
			}
			DestroyPreviewWorld();
		}

		private void DestroyPreviewWorld()
		{
			ReleaseRenderTexture();
			if (previewWorld != null)
			{
				DestroyRuntimeObject(previewWorld);
			}
			if (bakedMesh != null)
			{
				DestroyRuntimeObject(bakedMesh);
			}
			if (clickableMesh != null)
			{
				DestroyRuntimeObject(clickableMesh);
			}
			if (previewOutlineMesh != null)
			{
				DestroyRuntimeObject(previewOutlineMesh);
			}
			previewWorld = null;
			modelPivot = null;
			previewModel = null;
			previewModelAnchorCenter = Vector3.zero;
			previewFilter = null;
			previewRenderer = null;
			previewHair = null;
			previewOutlineRenderer = null;
			previewOutlineFilter = null;
			previewCollider = null;
			previewAnimationRoot = null;
			previewAnimator = null;
			previewAnimatedRenderer = null;
			previewIdleClip = null;
			previewCamera = null;
			bakedMesh = null;
			clickableMesh = null;
			previewOutlineMesh = null;
			if (previewOutlineMaterial != null)
			{
				DestroyRuntimeObject(previewOutlineMaterial);
			}
			previewOutlineMaterial = null;
			idleAnimationTime = 0f;
			previewIdleStartedAt = 0f;
			nextHoverColliderRefreshAt = 0f;
			clickablePoseTime = float.NaN;
			previewHead = null;
			previewLeftFoot = null;
			previewRightFoot = null;
			lastEyeOffset = new Vector4(float.NaN, 0f, 0f, 0f);
			lastMouthOpen = float.NaN;
			lastSpeaking = float.NaN;
		}

		private void ReleaseRenderTexture()
		{
			if (display != null && display.texture == renderTexture)
			{
				display.texture = null;
				display.enabled = false;
			}
			if (previewCamera != null)
			{
				previewCamera.targetTexture = null;
			}
			if (!(renderTexture == null))
			{
				renderTexture.Release();
				DestroyRuntimeObject(renderTexture);
				renderTexture = null;
			}
		}

		private static void DestroyRuntimeObject(UnityEngine.Object value)
		{
			if (!(value == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
		}
	}
}
