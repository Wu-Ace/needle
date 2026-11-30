using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayGambleWheelMarker : MonoBehaviour
	{
		[SerializeField]
		private Transform wheelPivot;

		[SerializeField]
		private Collider rareHaySocket;

		private const string RuntimePresentationName = "Runtime Wheel Labels";

		private const string RuntimeSegmentRootName = "Runtime Wheel Segments";

		private const string AuthoredStandRootName = "Authored Wheel Stand";

		private const float TickDegrees = 15f;

		private const float OfferingHandoffProgress = 0.14f;

		private const float SelectedPulseDuration = 0.72f;

		private HaystackDirector director;

		private Quaternion wheelBaseRotation = Quaternion.identity;

		private TextMeshPro resultLabel;

		private readonly List<Mesh> runtimeSegmentMeshes = new List<Mesh>();

		private readonly List<Material> runtimeModelMaterials = new List<Material>();

		private readonly MeshRenderer[] segmentRenderers = new MeshRenderer[5];

		private readonly MaterialPropertyBlock[] segmentBlocks = new MaterialPropertyBlock[5];

		private readonly Color[] segmentBaseColors = new Color[5];

		private Material runtimeSegmentMaterial;

		private Transform runtimePointer;

		private Vector3 pointerBaseScale;

		private float pointerPulse;

		private GameObject offeringVisual;

		private MeshRenderer offeringRenderer;

		private MaterialPropertyBlock offeringBlock;

		private uint offeringSequence;

		private bool offeringFlashArmed;

		private bool presentationPrimed;

		private uint observedSequence;

		private bool observedActive;

		private int lastTickOrdinal;

		private int selectedOutcome = -1;

		private float selectedPulseElapsed;

		private bool initialized;

		public Transform WheelPivot => wheelPivot;

		public Collider RareHaySocket => rareHaySocket;

		public Transform OutlineRoot => base.transform;

		public bool IsSpinning
		{
			get
			{
				if (director != null)
				{
					return director.GambleSpinState.Active;
				}
				return false;
			}
		}

		private void Awake()
		{
			Initialize();
		}

		private void OnEnable()
		{
			if (Application.isPlaying)
			{
				Initialize();
			}
		}

		private void OnValidate()
		{
			if (wheelPivot == null)
			{
				wheelPivot = base.transform.Find("Wheel Pivot");
			}
			if (rareHaySocket == null)
			{
				Transform transform = base.transform.Find("Rare Hay Socket");
				if (transform != null)
				{
					rareHaySocket = transform.GetComponent<Collider>();
				}
			}
			if (rareHaySocket != null)
			{
				rareHaySocket.isTrigger = true;
			}
		}

		private void Initialize()
		{
			if (initialized)
			{
				return;
			}
			OnValidate();
			if (wheelPivot != null)
			{
				wheelBaseRotation = wheelPivot.localRotation;
			}
			if (rareHaySocket != null)
			{
				rareHaySocket.isTrigger = true;
				HayGambleWheelSocket component = rareHaySocket.GetComponent<HayGambleWheelSocket>();
				if (component != null)
				{
					component.DisablePhysicalDeposits();
				}
			}
			EnsureWheelSegments();
			BindAuthoredWheelModel();
			EnsureOfferingVisual();
			EnsureRuntimeLabels();
			initialized = true;
		}

		private void OnDestroy()
		{
			for (int i = 0; i < runtimeSegmentMeshes.Count; i++)
			{
				if (runtimeSegmentMeshes[i] != null)
				{
					UnityEngine.Object.Destroy(runtimeSegmentMeshes[i]);
				}
			}
			runtimeSegmentMeshes.Clear();
			if (runtimeSegmentMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeSegmentMaterial);
			}
			for (int j = 0; j < runtimeModelMaterials.Count; j++)
			{
				if (runtimeModelMaterials[j] != null)
				{
					UnityEngine.Object.Destroy(runtimeModelMaterials[j]);
				}
			}
			runtimeModelMaterials.Clear();
		}

		private void LateUpdate()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			if (!initialized)
			{
				Initialize();
			}
			if (director == null || !director.isActiveAndEnabled || !director.IsSpawned)
			{
				HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out director);
			}
			if (!(director == null) && !(wheelPivot == null))
			{
				HayGambleSpinState gambleSpinState = director.GambleSpinState;
				float angle = gambleSpinState.TargetRotationDegrees;
				float progress = (gambleSpinState.Active ? ResolveSpinProgress(gambleSpinState) : 1f);
				if (gambleSpinState.Active)
				{
					angle = Mathf.LerpUnclamped(gambleSpinState.StartRotationDegrees, gambleSpinState.TargetRotationDegrees, EvaluateSpinProgress(progress));
				}
				wheelPivot.localRotation = wheelBaseRotation * Quaternion.AngleAxis(angle, Vector3.forward);
				UpdateSequencePresentation(gambleSpinState, progress, angle, Time.unscaledDeltaTime);
				RefreshResultLabel(gambleSpinState);
			}
		}

		public static bool CanAccept(HayPiecePickup pickup)
		{
			if (pickup != null)
			{
				return HayGambleWheelMath.IsAcceptableStake(pickup.IsHeld, pickup.IsNeedle, pickup.IsBundle, pickup.Rarity);
			}
			return false;
		}

		private float ResolveSpinProgress(HayGambleSpinState state)
		{
			double num = Mathf.Max(0.01f, state.Duration);
			return Mathf.Clamp01((float)((director.SynchronizedNetworkTime - state.StartedAt) / num));
		}

		private void UpdateSequencePresentation(HayGambleSpinState state, float progress, float angle, float deltaTime)
		{
			int num = ResolveTickOrdinal(angle);
			if (!presentationPrimed)
			{
				presentationPrimed = true;
				observedSequence = state.Sequence;
				observedActive = state.Active;
				lastTickOrdinal = num;
				if (state.Active)
				{
					BeginOffering(state, progress);
				}
			}
			else if (state.Sequence != observedSequence)
			{
				observedSequence = state.Sequence;
				observedActive = state.Active;
				lastTickOrdinal = num;
				if (state.Active)
				{
					BeginOffering(state, progress);
				}
			}
			else if (observedActive && !state.Active)
			{
				CompleteSequencePresentation(state);
				observedActive = false;
			}
			if (state.Active && num != lastTickOrdinal)
			{
				lastTickOrdinal = num;
				float num2 = ResolveTickStrength(progress);
				pointerPulse = Mathf.Max(pointerPulse, num2);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.GambleTick, (runtimePointer != null) ? runtimePointer.position : wheelPivot.position, Mathf.Lerp(0.78f, 1.08f, num2), Mathf.Lerp(0.38f, 0.82f, num2));
			}
			UpdateOffering(state, progress);
			UpdatePointerPulse(deltaTime);
			UpdateSelectedPulse(deltaTime);
		}

		private void CompleteSequencePresentation(HayGambleSpinState state)
		{
			selectedOutcome = Mathf.Clamp(state.OutcomeIndex, 0, 4);
			selectedPulseElapsed = 0f;
			Vector3 vector = ((rareHaySocket != null) ? rareHaySocket.bounds.center : (base.transform.position + Vector3.up));
			bool flag = state.Payout > 0;
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.GambleResult, vector, flag ? 1.08f : 0.78f, flag ? 1f : 0.68f);
			GameplayVfxRouter.Play(flag ? GameplayVfxEvent.PurchaseBurst : GameplayVfxEvent.ContactPuff, vector, flag ? 1f : 0.55f);
		}

		private void BeginOffering(HayGambleSpinState state, float progress)
		{
			offeringSequence = state.Sequence;
			offeringFlashArmed = progress < 0.14f;
			if (offeringVisual != null)
			{
				offeringVisual.SetActive(progress < 0.14f);
			}
			ApplyOfferingColor(state.SourceRarity, 0f);
		}

		private void UpdateOffering(HayGambleSpinState state, float progress)
		{
			if (offeringVisual == null)
			{
				return;
			}
			if (!state.Active || state.Sequence != offeringSequence || progress >= 0.14f)
			{
				if (offeringVisual.activeSelf)
				{
					offeringVisual.SetActive(value: false);
					if (offeringFlashArmed)
					{
						Vector3 position = ResolveSocketPosition();
						GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, position, 0.75f);
						offeringFlashArmed = false;
					}
				}
				return;
			}
			if (!offeringVisual.activeSelf)
			{
				offeringVisual.SetActive(value: true);
			}
			float num = Mathf.Clamp01(progress / 0.14f);
			float t = SmoothStep01(num);
			Vector3 vector = ResolveSocketPosition();
			Vector3 a = vector + base.transform.right * 0.82f + base.transform.up * 0.62f - base.transform.forward * 0.34f;
			offeringVisual.transform.position = Vector3.LerpUnclamped(a, vector, t);
			offeringVisual.transform.rotation = Quaternion.Slerp(base.transform.rotation * Quaternion.Euler(0f, 0f, -35f), (rareHaySocket != null) ? rareHaySocket.transform.rotation : base.transform.rotation, t) * Quaternion.AngleAxis(num * 280f, Vector3.up);
			float num2 = Mathf.InverseLerp(0.72f, 1f, num);
			offeringVisual.transform.localScale = new Vector3(0.075f, 0.34f, 0.055f) * Mathf.Lerp(1f, 1.32f, num2);
			ApplyOfferingColor(state.SourceRarity, num2);
		}

		private void UpdatePointerPulse(float deltaTime)
		{
			if (!(runtimePointer == null))
			{
				pointerPulse = Mathf.MoveTowards(pointerPulse, 0f, deltaTime * 5.5f);
				runtimePointer.localScale = pointerBaseScale * (1f + pointerPulse * 0.16f);
			}
		}

		private void UpdateSelectedPulse(float deltaTime)
		{
			if (selectedOutcome < 0 || selectedOutcome >= segmentRenderers.Length)
			{
				return;
			}
			selectedPulseElapsed += Mathf.Max(0f, deltaTime);
			float num = Mathf.Clamp01(selectedPulseElapsed / 0.72f);
			float num2 = Mathf.Abs(Mathf.Sin(num * MathF.PI * 3f)) * (1f - num);
			ApplySegmentColor(selectedOutcome, Color.Lerp(segmentBaseColors[selectedOutcome], Color.white, num2 * 0.48f));
			Transform transform = ((segmentRenderers[selectedOutcome] != null) ? segmentRenderers[selectedOutcome].transform : null);
			if (transform != null)
			{
				transform.localScale = Vector3.one * (1f + num2 * 0.045f);
			}
			if (!(num < 1f))
			{
				ApplySegmentColor(selectedOutcome, segmentBaseColors[selectedOutcome]);
				if (transform != null)
				{
					transform.localScale = Vector3.one;
				}
				selectedOutcome = -1;
			}
		}

		private Vector3 ResolveSocketPosition()
		{
			if (!(rareHaySocket != null))
			{
				return base.transform.position + base.transform.up * 0.9f - base.transform.forward * 0.7f;
			}
			return rareHaySocket.bounds.center;
		}

		private void ApplyOfferingColor(HayRarity rarity, float flash)
		{
			if (!(offeringRenderer == null) && offeringBlock != null)
			{
				Color value = Color.Lerp(rarity switch
				{
					HayRarity.Gold => new Color(1f, 0.66f, 0.08f, 1f), 
					HayRarity.Lapis => new Color(0.12f, 0.38f, 0.95f, 1f), 
					HayRarity.Diamond => new Color(0.42f, 0.94f, 1f, 1f), 
					_ => new Color(0.91f, 0.54f, 0.12f, 1f), 
				}, Color.white, flash * 0.72f);
				offeringBlock.SetColor("_BaseColor", value);
				offeringBlock.SetColor("_Color", value);
				offeringRenderer.SetPropertyBlock(offeringBlock);
			}
		}

		private void ApplySegmentColor(int outcome, Color color)
		{
			MeshRenderer meshRenderer = segmentRenderers[outcome];
			MaterialPropertyBlock materialPropertyBlock = segmentBlocks[outcome];
			if (!(meshRenderer == null) && materialPropertyBlock != null)
			{
				materialPropertyBlock.SetColor("_BaseColor", color);
				materialPropertyBlock.SetColor("_Color", color);
				meshRenderer.SetPropertyBlock(materialPropertyBlock);
			}
		}

		internal static float EvaluateSpinProgress(float progress)
		{
			progress = Mathf.Clamp01(progress);
			return progress * progress * progress * (progress * (progress * 6f - 15f) + 10f);
		}

		internal static int ResolveTickOrdinal(float angleDegrees)
		{
			return Mathf.FloorToInt(angleDegrees / 15f);
		}

		internal static float ResolveTickStrength(float progress)
		{
			progress = Mathf.Clamp01(progress);
			if (progress <= 0.28f)
			{
				return Mathf.Lerp(0.48f, 1f, SmoothStep01(progress / 0.28f));
			}
			return Mathf.Lerp(1f, 0.32f, SmoothStep01((progress - 0.28f) / 0.72f));
		}

		private static float SmoothStep01(float progress)
		{
			progress = Mathf.Clamp01(progress);
			return progress * progress * (3f - 2f * progress);
		}

		private void EnsureRuntimeLabels(bool authoring = false)
		{
			if ((!Application.isPlaying && !authoring) || wheelPivot == null)
			{
				return;
			}
			Transform transform = base.transform.Find("Runtime Wheel Labels");
			if (transform != null && !authoring)
			{
				resultLabel = transform.Find("Result")?.GetComponent<TextMeshPro>();
				return;
			}
			GameObject gameObject = ((transform != null) ? transform.gameObject : new GameObject("Runtime Wheel Labels"));
			if (transform == null)
			{
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			}
			CreateWorldLabel(gameObject.transform, "Title", "RARE HAY WHEEL", new Vector3(0f, 4.68f, -0.24f), 2.25f, new Color(1f, 0.91f, 0.63f));
			CreateWorldLabel(gameObject.transform, "Odds", "0x 58%   1x 29.75%   2x 9%\n5x 3%   100x 0.25%", new Vector3(0f, 4.46f, -0.24f), 0.9f, new Color(0.84f, 0.79f, 0.67f));
			resultLabel = CreateWorldLabel(gameObject.transform, "Result", "HOLD RARE HAY + PRESS E", new Vector3(0f, 0.66f, -1.102f), 1.3f, Color.white);
			for (int i = 0; i < 5; i++)
			{
				float num = HayGambleWheelMath.ResolveSegmentCenterDegrees(i);
				float f = (90f + num) * (MathF.PI / 180f);
				float num2 = i switch
				{
					3 => 0.85f, 
					4 => 1.28f, 
					_ => 1.02f, 
				};
				CreateWorldLabel(localPosition: new Vector3(Mathf.Cos(f) * num2, Mathf.Sin(f) * num2, -0.19f), parent: wheelPivot, name: $"Outcome {i}", text: $"{HayGambleWheelMath.GetMultiplier(i)}x", fontSize: i switch
				{
					3 => 1.8f, 
					4 => 1.35f, 
					_ => 3.4f, 
				}, color: (i == 4) ? new Color(0.42f, 0.95f, 1f) : Color.white).transform.localRotation = Quaternion.identity;
			}
		}

		private void EnsureOfferingVisual()
		{
			if (!Application.isPlaying || offeringVisual != null)
			{
				return;
			}
			Shader shader = Shader.Find("Needle in a Haystack/Stylized PBR Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			if (!(shader == null))
			{
				Material sharedMaterial = CreateModelMaterial(shader, "Wheel Cosmetic Rare Hay", new Color(0.91f, 0.54f, 0.12f, 1f), 0.06f);
				offeringVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
				offeringVisual.name = "Pooled Rare Hay Offering";
				offeringVisual.layer = base.gameObject.layer;
				offeringVisual.transform.SetParent(base.transform, worldPositionStays: false);
				Collider component = offeringVisual.GetComponent<Collider>();
				if (component != null)
				{
					component.enabled = false;
					UnityEngine.Object.Destroy(component);
				}
				offeringRenderer = offeringVisual.GetComponent<MeshRenderer>();
				offeringRenderer.sharedMaterial = sharedMaterial;
				offeringRenderer.shadowCastingMode = ShadowCastingMode.Off;
				offeringRenderer.receiveShadows = false;
				offeringBlock = new MaterialPropertyBlock();
				offeringVisual.SetActive(value: false);
			}
		}

		private void EnsureWheelSegments(bool authoring = false)
		{
			if ((!Application.isPlaying && !authoring) || wheelPivot == null)
			{
				return;
			}
			Transform transform = wheelPivot.Find("Runtime Wheel Segments");
			if (transform != null)
			{
				for (int i = 0; i < 5; i++)
				{
					segmentRenderers[i] = transform.Find($"Outcome {i} Sector")?.GetComponent<MeshRenderer>();
					segmentBlocks[i] = new MaterialPropertyBlock();
					segmentBaseColors[i] = ResolveSectorColor(i);
					ApplySegmentColor(i, segmentBaseColors[i]);
				}
				return;
			}
			Shader shader = Shader.Find("Needle in a Haystack/Stylized PBR Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			if (!(shader == null))
			{
				runtimeSegmentMaterial = new Material(shader);
				runtimeSegmentMaterial.name = "Rare Hay Wheel Runtime Sectors";
				runtimeSegmentMaterial.hideFlags = HideFlags.HideAndDontSave;
				GameObject gameObject = new GameObject("Runtime Wheel Segments");
				gameObject.transform.SetParent(wheelPivot, worldPositionStays: false);
				int num = 0;
				for (int j = 0; j < 5; j++)
				{
					int basisPoints = HayGambleWheelMath.GetBasisPoints(j);
					float num2 = 90f + (float)num / 10000f * 360f;
					float num3 = (float)basisPoints / 10000f * 360f;
					float num4 = Mathf.Min(1.2f, num3 * 0.12f);
					CreateWheelSector(gameObject.transform, j, num2 + num4 * 0.5f, num2 + num3 - num4 * 0.5f, ResolveSectorColor(j));
					num += basisPoints;
				}
			}
		}

		private void CreateWheelSector(Transform parent, int outcome, float startDegrees, float endDegrees, Color color)
		{
			float num = Mathf.Max(0.05f, endDegrees - startDegrees);
			int num2 = Mathf.Max(1, Mathf.CeilToInt(num / 12f));
			Vector3[] array = new Vector3[num2 + 2];
			Vector3[] array2 = new Vector3[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			int[] array4 = new int[num2 * 3];
			array[0] = new Vector3(0f, 0f, -0.09f);
			array2[0] = Vector3.back;
			array3[0] = new Vector2(0.5f, 0.5f);
			for (int i = 0; i <= num2; i++)
			{
				float f = Mathf.Lerp(startDegrees, endDegrees, (float)i / (float)num2) * (MathF.PI / 180f);
				float num3 = Mathf.Cos(f);
				float num4 = Mathf.Sin(f);
				array[i + 1] = new Vector3(num3 * 1.42f, num4 * 1.42f, -0.09f);
				array2[i + 1] = Vector3.back;
				array3[i + 1] = new Vector2(num3 * 0.5f + 0.5f, num4 * 0.5f + 0.5f);
				if (i < num2)
				{
					int num5 = i * 3;
					array4[num5] = 0;
					array4[num5 + 1] = i + 2;
					array4[num5 + 2] = i + 1;
				}
			}
			GameObject obj = new GameObject($"Outcome {outcome} Sector");
			obj.transform.SetParent(parent, worldPositionStays: false);
			Mesh mesh = new Mesh
			{
				name = $"Rare Hay Wheel Outcome {outcome}",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array,
				normals = array2,
				uv = array3,
				triangles = array4
			};
			runtimeSegmentMeshes.Add(mesh);
			mesh.RecalculateBounds();
			obj.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = runtimeSegmentMaterial;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			materialPropertyBlock.SetColor("_BaseColor", color);
			materialPropertyBlock.SetColor("_Color", color);
			meshRenderer.SetPropertyBlock(materialPropertyBlock);
			segmentRenderers[outcome] = meshRenderer;
			segmentBlocks[outcome] = materialPropertyBlock;
			segmentBaseColors[outcome] = color;
		}

		private void BindAuthoredWheelModel()
		{
			runtimePointer = base.transform.Find("Authored Wheel Stand/Fixed Pointer");
			if (runtimePointer != null)
			{
				pointerBaseScale = runtimePointer.localScale;
			}
		}

		private Material CreateModelMaterial(Shader shader, string materialName, Color color, float smoothness)
		{
			Material material = new Material(shader)
			{
				name = materialName,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", smoothness);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0f);
			}
			runtimeModelMaterials.Add(material);
			return material;
		}

		private static Color ResolveSectorColor(int outcome)
		{
			return outcome switch
			{
				0 => new Color(0.37f, 0.16f, 0.1f, 1f), 
				1 => new Color(0.72f, 0.38f, 0.12f, 1f), 
				2 => new Color(0.94f, 0.63f, 0.12f, 1f), 
				3 => new Color(0.16f, 0.42f, 0.48f, 1f), 
				4 => new Color(0.24f, 0.82f, 0.9f, 1f), 
				_ => Color.white, 
			};
		}

		private void RefreshResultLabel(HayGambleSpinState state)
		{
			if (!(resultLabel == null))
			{
				string text = (state.Active ? "SPINNING..." : ((state.Sequence != 0) ? ((state.Payout > 0) ? $"{state.Multiplier}x   +${EconomyDisplay.Money(state.Payout)}" : "0x   NO PAYOUT") : "HOLD RARE HAY + PRESS E"));
				if (!string.Equals(resultLabel.text, text, StringComparison.Ordinal))
				{
					resultLabel.text = text;
				}
			}
		}

		private static TextMeshPro CreateWorldLabel(Transform parent, string name, string text, Vector3 localPosition, float fontSize, Color color)
		{
			Transform transform = parent.Find(name);
			GameObject gameObject = ((transform != null) ? transform.gameObject : new GameObject(name));
			if (transform == null)
			{
				gameObject.transform.SetParent(parent, worldPositionStays: false);
			}
			gameObject.transform.localPosition = localPosition;
			gameObject.transform.localRotation = Quaternion.identity;
			TextMeshPro textMeshPro = gameObject.GetComponent<TextMeshPro>();
			if (textMeshPro == null)
			{
				textMeshPro = gameObject.AddComponent<TextMeshPro>();
			}
			textMeshPro.font = Resources.Load<TMP_FontAsset>("Main Display SDF") ?? TMP_Settings.defaultFontAsset;
			textMeshPro.text = text;
			textMeshPro.fontSize = fontSize;
			textMeshPro.color = color;
			textMeshPro.alignment = TextAlignmentOptions.Center;
			textMeshPro.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshPro.rectTransform.sizeDelta = new Vector2(8f, 1.4f);
			return textMeshPro;
		}
	}
}
