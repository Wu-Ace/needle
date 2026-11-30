using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class CrewSuitColor : NetworkBehaviour
	{
		[Serializable]
		private sealed class SavedAppearance
		{
			public string top;

			public string pants;

			public string helmet;

			public string gloves;

			public string boots;

			public string accent;

			public int expression;

			public int hair;
		}

		public const string PreferenceKey = "NeedleInAHaystack.SuitColor";

		public const string AppearancePreferenceKey = "NeedleInAHaystack.Appearance.V2";

		public const byte JumpsuitPartId = 32;

		public const byte HelmetPartId = 80;

		public const byte GlovesPartId = 128;

		public const byte BootsPartId = 176;

		public const byte AccentPartId = 224;

		public static readonly string[] PaletteColorNames = new string[12]
		{
			"YELLOW", "ORANGE", "RED", "PINK", "PURPLE", "BLUE", "TEAL", "GREEN", "NAVY", "TAN",
			"CREAM", "CHARCOAL"
		};

		public static readonly string[] ColorNames = PaletteColorNames;

		private static readonly Color32[] PaletteValues = new Color32[12]
		{
			Hex(229, 182, 63),
			Hex(244, 122, 31),
			Hex(217, 74, 69),
			Hex(213, 106, 159),
			Hex(125, 91, 176),
			Hex(62, 120, 194),
			Hex(60, 154, 153),
			Hex(95, 154, 77),
			Hex(36, 59, 104),
			Hex(184, 138, 84),
			Hex(238, 229, 199),
			Hex(44, 45, 51)
		};

		public static readonly string[] SkinToneNames = new string[12]
		{
			"PORCELAIN", "FAIR", "LIGHT", "WARM LIGHT", "BEIGE", "GOLDEN", "OLIVE", "TAN", "BROWN", "DEEP BROWN",
			"DARK", "DEEP"
		};

		private static readonly Color32[] SkinToneValues = new Color32[12]
		{
			Hex(246, 216, 198),
			Hex(240, 199, 170),
			Hex(227, 176, 141),
			Hex(214, 157, 119),
			Hex(201, 139, 102),
			Hex(185, 121, 80),
			Hex(167, 109, 73),
			Hex(148, 93, 61),
			Hex(124, 75, 49),
			Hex(99, 58, 40),
			Hex(75, 43, 32),
			Hex(52, 31, 24)
		};

		[Tooltip("The first material is the clean neutral source. Older variants remain assigned only so existing prefabs migrate without losing references.")]
		[SerializeField]
		private Material[] suitMaterials = Array.Empty<Material>();

		[SerializeField]
		private Renderer bodyRenderer;

		[SerializeField]
		private Renderer armsRenderer;

		private readonly NetworkVariable<CrewAppearanceState> networkAppearance = new NetworkVariable<CrewAppearanceState>(CreateDefaultAppearance(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private static readonly int CustomizationEnabledId = Shader.PropertyToID("_CrewCustomizationEnabled");

		private static readonly int PartOverrideId = Shader.PropertyToID("_CrewPartOverride");

		private static readonly int TopColorId = Shader.PropertyToID("_CrewTopColor");

		private static readonly int PantsColorId = Shader.PropertyToID("_CrewPantsColor");

		private static readonly int HelmetColorId = Shader.PropertyToID("_CrewHelmetColor");

		private static readonly int GlovesColorId = Shader.PropertyToID("_CrewGlovesColor");

		private static readonly int BootsColorId = Shader.PropertyToID("_CrewBootsColor");

		private static readonly int AccentColorId = Shader.PropertyToID("_CrewAccentColor");

		private static readonly int FaceEnabledId = Shader.PropertyToID("_CrewFaceEnabled");

		private static readonly int FaceExpressionId = Shader.PropertyToID("_CrewFaceExpression");

		private static readonly int HairEnabledId = Shader.PropertyToID("_CrewHairEnabled");

		private CrewAppearanceState presentedAppearance = CreateDefaultAppearance();

		private CrewAppearanceState renderedAppearance = CreateDefaultAppearance();

		private CrewAppearanceState appearanceBlendFrom;

		private CrewAppearanceState appearanceBlendTo;

		private float appearanceBlendStartedAt = float.NegativeInfinity;

		private float nextAppearanceBlendRenderAt;

		private const float AppearanceBlendDuration = 0.16f;

		private const float AppearanceBlendRenderInterval = 0.05f;

		private MaterialPropertyBlock propertyBlock;

		private FirstPersonArmsRig firstPersonArms;

		private FirstPersonLegsRig firstPersonLegs;

		private Renderer appliedArmsViewmodel;

		private Renderer appliedLegsViewmodel;

		private bool ownerSavedAppearancePushPending;

		private float nextAppearancePublishAt;

		private const float AppearancePublishInterval = 0.2f;

		private int appliedGloveUpgradeLevel = int.MinValue;

		private HaystackDirector observedGloveUpgradeDirector;

		private CrewAppearanceState? localViewAppearance;

		public static IReadOnlyList<CrewAppearancePart> CustomizableParts { get; } = Array.AsReadOnly(new CrewAppearancePart[5]
		{
			CrewAppearancePart.Top,
			CrewAppearancePart.Helmet,
			CrewAppearancePart.Gloves,
			CrewAppearancePart.Boots,
			CrewAppearancePart.Accent
		});

		public static IReadOnlyList<Color32> Palette { get; } = Array.AsReadOnly(PaletteValues);

		public static IReadOnlyList<Color32> SkinTonePalette { get; } = Array.AsReadOnly(SkinToneValues);

		public static Color32 DefaultSkinTone => SkinToneValues[1];

		public bool HasLocalViewAppearance => localViewAppearance.HasValue;

		public int ColorCount => PaletteValues.Length;

		public CrewAppearanceState CurrentAppearance => localViewAppearance ?? presentedAppearance;

		public CrewFaceExpression CurrentFaceExpression => CurrentAppearance.Expression;

		public int CurrentColorIndex => FindNearestPaletteIndex(CurrentAppearance.GetColor(CrewAppearancePart.Top));

		public string CurrentColorName => PaletteColorNames[CurrentColorIndex];

		public event Action AppearanceChanged;

		internal void SetLocalViewAppearance(CrewAppearanceState appearance)
		{
			localViewAppearance = Normalize(appearance);
			ApplyAppearanceToRenderers();
			AppearanceChanged?.Invoke();
		}

		internal void ClearLocalViewAppearance()
		{
			localViewAppearance = null;
			ApplyAppearanceToRenderers();
			AppearanceChanged?.Invoke();
		}

		public static string GetPartDisplayName(CrewAppearancePart part)
		{
			return part switch
			{
				CrewAppearancePart.Top => "JUMPSUIT", 
				CrewAppearancePart.Pants => "JUMPSUIT", 
				CrewAppearancePart.Helmet => "HEAD", 
				CrewAppearancePart.Gloves => "GLOVES", 
				CrewAppearancePart.Boots => "BOOTS", 
				CrewAppearancePart.Accent => "STRAP", 
				_ => "JUMPSUIT", 
			};
		}

		public static byte GetAuthoredPartId(CrewAppearancePart part)
		{
			return part switch
			{
				CrewAppearancePart.Helmet => 80, 
				CrewAppearancePart.Gloves => 128, 
				CrewAppearancePart.Boots => 176, 
				CrewAppearancePart.Accent => 224, 
				_ => 32, 
			};
		}

		public static CrewAppearancePart DecodeAuthoredPartColor(Color32 color)
		{
			int r = color.r;
			if (r >= 200)
			{
				return CrewAppearancePart.Accent;
			}
			if (r >= 152)
			{
				return CrewAppearancePart.Boots;
			}
			if (r >= 104)
			{
				return CrewAppearancePart.Gloves;
			}
			if (r >= 56)
			{
				return CrewAppearancePart.Helmet;
			}
			return CrewAppearancePart.Top;
		}

		public static bool TryDecodeAuthoredPart(Mesh mesh, int triangleIndex, out CrewAppearancePart part)
		{
			part = CrewAppearancePart.Top;
			if (mesh == null || triangleIndex < 0)
			{
				return false;
			}
			Color32[] colors = mesh.colors32;
			if (colors == null || colors.Length != mesh.vertexCount)
			{
				return false;
			}
			int[] triangles = mesh.triangles;
			int num = triangleIndex * 3;
			if (num < 0 || num + 2 >= triangles.Length)
			{
				return false;
			}
			Color32 color = colors[triangles[num]];
			Color32 color2 = colors[triangles[num + 1]];
			Color32 color3 = colors[triangles[num + 2]];
			if (color.r != color2.r || color.r != color3.r)
			{
				return false;
			}
			part = DecodeAuthoredPartColor(color);
			return true;
		}

		private void Awake()
		{
			propertyBlock = new MaterialPropertyBlock();
			firstPersonArms = GetComponent<FirstPersonArmsRig>();
			firstPersonLegs = GetComponent<FirstPersonLegsRig>();
			SyncStrongGripUpgradePresentation(allowBurst: false);
			renderedAppearance = presentedAppearance;
			UseNeutralSourceMaterial();
			ApplyAppearanceToRenderers();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (bodyRenderer is SkinnedMeshRenderer playerBody && playerBody.sharedMesh &&
			    playerBody.sharedMesh.name.StartsWith("CrewMember_Styled"))
				RecoveryCharacterArt.Replace(playerBody);
			NetworkVariable<CrewAppearanceState> networkVariable = networkAppearance;
			networkVariable.OnValueChanged = (NetworkVariable<CrewAppearanceState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<CrewAppearanceState>.OnValueChangedDelegate(HandleAppearanceChanged));
			UseNeutralSourceMaterial();
			if (base.IsOwner)
			{
				presentedAppearance = LoadSavedAppearance();
				presentedAppearance.Skins = SkinInventory.Instance.Loadout;
				SkinInventory.Instance.Changed += HandleSkinInventoryChanged;
				ownerSavedAppearancePushPending = true;
			}
			else
			{
				presentedAppearance = Normalize(networkAppearance.Value);
			}
			SyncStrongGripUpgradePresentation(allowBurst: false);
			renderedAppearance = presentedAppearance;
			appearanceBlendStartedAt = float.NegativeInfinity;
			ApplyAppearanceToRenderers();
			AppearanceChanged?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			localViewAppearance = null;
			ownerSavedAppearancePushPending = false;
			if (SkinInventory.Existing != null)
			{
				SkinInventory.Existing.Changed -= HandleSkinInventoryChanged;
			}
			NetworkVariable<CrewAppearanceState> networkVariable = networkAppearance;
			networkVariable.OnValueChanged = (NetworkVariable<CrewAppearanceState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<CrewAppearanceState>.OnValueChangedDelegate(HandleAppearanceChanged));
			base.OnNetworkDespawn();
		}

		private void HandleSkinInventoryChanged()
		{
			if (base.IsOwner && base.IsSpawned)
			{
				CrewAppearanceState appearance = presentedAppearance;
				appearance.Skins = SkinInventory.Instance.Loadout;
				SetLocalAppearance(appearance, persist: false);
			}
		}

		private void Update()
		{
			if (ownerSavedAppearancePushPending && base.IsSpawned && base.IsOwner)
			{
				PublishPendingAppearance(commit: false);
			}
		}

		private void PublishPendingAppearance(bool commit)
		{
			if (ownerSavedAppearancePushPending && base.IsSpawned && base.IsOwner && (commit || !(Time.unscaledTime < nextAppearancePublishAt)))
			{
				ownerSavedAppearancePushPending = false;
				nextAppearancePublishAt = Time.unscaledTime + 0.2f;
				if (networkAppearance.Value != presentedAppearance)
				{
					networkAppearance.Value = presentedAppearance;
				}
			}
		}

		private void LateUpdate()
		{
			TickAppearanceBlend();
			SyncStrongGripUpgradePresentation(allowBurst: true);
			Renderer renderer = ((firstPersonArms != null) ? firstPersonArms.ViewmodelRenderer : null);
			if (renderer != appliedArmsViewmodel)
			{
				appliedArmsViewmodel = renderer;
				ApplyRenderer(appliedArmsViewmodel, 1f);
			}
			Renderer renderer2 = ((firstPersonLegs != null) ? firstPersonLegs.ViewmodelRenderer : null);
			if (renderer2 != appliedLegsViewmodel)
			{
				appliedLegsViewmodel = renderer2;
				ApplyRenderer(appliedLegsViewmodel, 2f);
			}
		}

		public Color32 GetPartColor(CrewAppearancePart part)
		{
			return presentedAppearance.GetColor(part);
		}

		public static void ApplyStandaloneAppearance(Renderer target, CrewAppearanceState appearance, float partOverride = 0f)
		{
			if (!(target == null))
			{
				MaterialPropertyBlock block = new MaterialPropertyBlock();
				ApplyAppearanceBlock(target, Normalize(appearance), partOverride, block);
				if (partOverride < 0.5f)
				{
					CrewLongHair.Sync(target, appearance.Hair == CrewHairStyle.Long);
				}
			}
		}

		public void SetLocalPartPaletteIndex(CrewAppearancePart part, int paletteIndex)
		{
			Color32[] array = ((part == CrewAppearancePart.Helmet) ? SkinToneValues : PaletteValues);
			int num = WrapIndex(paletteIndex, array.Length);
			SetLocalPartColor(part, array[num]);
		}

		public void SetLocalPartColor(CrewAppearancePart part, Color color, bool persist = true)
		{
			SetLocalPartColor(part, (Color32)color, persist);
		}

		public void SetLocalPartColor(CrewAppearancePart part, Color32 color, bool persist = true)
		{
			if (part == CrewAppearancePart.Helmet)
			{
				color = SkinToneValues[FindNearestColorIndex(color, SkinToneValues)];
			}
			SetLocalAppearance(presentedAppearance.WithColor(part, color), persist);
		}

		public void SetLocalFaceExpression(CrewFaceExpression expression)
		{
			SetLocalAppearance(presentedAppearance.WithExpression(expression));
		}

		public void SetLocalHairStyle(CrewHairStyle style)
		{
			SetLocalAppearance(presentedAppearance.WithHairStyle(style));
		}

		public void ResetLocalAppearance()
		{
			SetLocalAppearance(CreateDefaultAppearance());
		}

		public void SetLocalAppearance(CrewAppearanceState appearance, bool persist = true)
		{
			if (!base.IsSpawned || !base.IsOwner)
			{
				return;
			}
			CrewAppearanceState crewAppearanceState = Normalize(appearance);
			if (presentedAppearance == crewAppearanceState)
			{
				renderedAppearance = crewAppearanceState;
				appearanceBlendStartedAt = float.NegativeInfinity;
				ApplyAppearanceToRenderers();
				if (persist)
				{
					PublishPendingAppearance(commit: true);
					SaveLocalAppearance(crewAppearanceState);
				}
				return;
			}
			presentedAppearance = crewAppearanceState;
			renderedAppearance = crewAppearanceState;
			appearanceBlendStartedAt = float.NegativeInfinity;
			ApplyAppearanceToRenderers();
			ownerSavedAppearancePushPending = true;
			PublishPendingAppearance(persist);
			if (persist)
			{
				SaveLocalAppearance(crewAppearanceState);
			}
			AppearanceChanged?.Invoke();
		}

		public void CommitLocalAppearance()
		{
			if (base.IsSpawned && base.IsOwner)
			{
				PublishPendingAppearance(commit: true);
				SaveLocalAppearance(presentedAppearance);
			}
		}

		public void CycleLocalSuitColor()
		{
			SetLocalSuitColor(CurrentColorIndex + 1);
		}

		public void SetLocalSuitColor(int colorIndex)
		{
			if (base.IsSpawned && base.IsOwner)
			{
				int num = WrapIndex(colorIndex, PaletteValues.Length);
				CrewAppearanceState appearance = presentedAppearance.WithColor(CrewAppearancePart.Top, PaletteValues[num]).WithColor(CrewAppearancePart.Pants, PaletteValues[num]);
				global::RecoveryPrefs.SetInt("NeedleInAHaystack.SuitColor", num);
				SetLocalAppearance(appearance);
			}
		}

		public static CrewSuitColor FindLocalOwner()
		{
			CrewSuitColor[] array = UnityEngine.Object.FindObjectsByType<CrewSuitColor>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].IsSpawned && array[i].IsOwner)
				{
					return array[i];
				}
			}
			return null;
		}

		private void HandleAppearanceChanged(CrewAppearanceState previous, CrewAppearanceState current)
		{
			CrewAppearanceState crewAppearanceState = Normalize(current);
			if (base.IsOwner)
			{
				renderedAppearance = presentedAppearance;
				appearanceBlendStartedAt = float.NegativeInfinity;
			}
			else
			{
				presentedAppearance = crewAppearanceState;
				BeginAppearanceBlend(presentedAppearance);
				AppearanceChanged?.Invoke();
			}
		}

		private void UseNeutralSourceMaterial()
		{
			if (suitMaterials != null && suitMaterials.Length != 0 && !(suitMaterials[0] == null))
			{
				Material sharedMaterial = suitMaterials[0];
				if (bodyRenderer != null && !RecoveryCharacterArt.HasReplacementBody(bodyRenderer))
				{
					bodyRenderer.sharedMaterial = sharedMaterial;
				}
				if (armsRenderer != null)
				{
					armsRenderer.sharedMaterial = sharedMaterial;
				}
			}
		}

		private void ApplyAppearanceToRenderers()
		{
			if (propertyBlock == null)
			{
				propertyBlock = new MaterialPropertyBlock();
			}
			ApplyRenderer(bodyRenderer, 0f);
			CrewLongHair.Sync(bodyRenderer, (localViewAppearance ?? renderedAppearance).Hair == CrewHairStyle.Long);
			ApplyRenderer(armsRenderer, 1f);
			appliedArmsViewmodel = ((firstPersonArms != null) ? firstPersonArms.ViewmodelRenderer : null);
			appliedLegsViewmodel = ((firstPersonLegs != null) ? firstPersonLegs.ViewmodelRenderer : null);
			ApplyRenderer(appliedArmsViewmodel, 1f);
			ApplyRenderer(appliedLegsViewmodel, 2f);
		}

		private void ApplyRenderer(Renderer target, float partOverride)
		{
			if (!(target == null))
			{
				ApplyAppearanceBlock(target, localViewAppearance ?? renderedAppearance, partOverride, propertyBlock);
			}
		}

		private static void ApplyAppearanceBlock(Renderer target, CrewAppearanceState appearance, float partOverride, MaterialPropertyBlock block)
		{
			if (RecoveryCharacterArt.HasReplacementBody(target))
				return;
			SkinPresentation.PrepareCrew(target);
			block.Clear();
			target.GetPropertyBlock(block);
			block.SetFloat(CustomizationEnabledId, 1f);
			block.SetFloat(PartOverrideId, partOverride);
			Color32 color = appearance.GetColor(CrewAppearancePart.Top);
			block.SetColor(TopColorId, color);
			block.SetColor(PantsColorId, color);
			block.SetColor(HelmetColorId, appearance.GetColor(CrewAppearancePart.Helmet));
			block.SetColor(GlovesColorId, appearance.GetColor(CrewAppearancePart.Gloves));
			block.SetColor(BootsColorId, appearance.GetColor(CrewAppearancePart.Boots));
			block.SetColor(AccentColorId, appearance.GetColor(CrewAppearancePart.Accent));
			block.SetFloat(FaceEnabledId, (partOverride < 0.5f) ? 1f : 0f);
			block.SetFloat(FaceExpressionId, (int)appearance.Expression);
			SkinPresentation.ApplyCrew(block, appearance.Skins);
			block.SetFloat(HairEnabledId, (partOverride < 0.5f) ? 1f : 0f);
			target.SetPropertyBlock(block);
		}

		private void SyncStrongGripUpgradePresentation(bool allowBurst)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != observedGloveUpgradeDirector)
			{
				observedGloveUpgradeDirector = activeLocalDirector;
				appliedGloveUpgradeLevel = ((activeLocalDirector != null) ? HayGloveUpgradeBalance.NormalizeLevel(activeLocalDirector.GloveUpgradeLevelFor(base.OwnerClientId)) : 0);
				return;
			}
			int num = ((activeLocalDirector != null) ? HayGloveUpgradeBalance.NormalizeLevel(activeLocalDirector.GloveUpgradeLevelFor(base.OwnerClientId)) : 0);
			if (num != appliedGloveUpgradeLevel)
			{
				bool flag = appliedGloveUpgradeLevel >= 0 && num > appliedGloveUpgradeLevel;
				appliedGloveUpgradeLevel = num;
				if (allowBurst && flag && base.IsSpawned && base.IsClient && base.IsOwner)
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.Upgrade, base.transform);
				}
			}
		}

		private void BeginAppearanceBlend(CrewAppearanceState target)
		{
			if (!Application.isPlaying)
			{
				renderedAppearance = target;
				appearanceBlendStartedAt = float.NegativeInfinity;
				return;
			}
			appearanceBlendFrom = renderedAppearance;
			appearanceBlendTo = target;
			appearanceBlendStartedAt = Time.unscaledTime;
			nextAppearanceBlendRenderAt = appearanceBlendStartedAt;
		}

		private void TickAppearanceBlend()
		{
			if (appearanceBlendStartedAt == float.NegativeInfinity)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (!(unscaledTime < nextAppearanceBlendRenderAt))
			{
				float num = Mathf.Clamp01((unscaledTime - appearanceBlendStartedAt) / 0.16f);
				float t = num * num * (3f - 2f * num);
				renderedAppearance = LerpAppearance(appearanceBlendFrom, appearanceBlendTo, t);
				ApplyAppearanceToRenderers();
				nextAppearanceBlendRenderAt = unscaledTime + 0.05f;
				if (!(num < 1f))
				{
					renderedAppearance = appearanceBlendTo;
					appearanceBlendStartedAt = float.NegativeInfinity;
				}
			}
		}

		private static CrewAppearanceState LerpAppearance(CrewAppearanceState from, CrewAppearanceState to, float t)
		{
			Color32 color = Color.Lerp(from.GetColor(CrewAppearancePart.Top), to.GetColor(CrewAppearancePart.Top), t);
			Color32 helmet = Color.Lerp(from.GetColor(CrewAppearancePart.Helmet), to.GetColor(CrewAppearancePart.Helmet), t);
			Color32 gloves = Color.Lerp(from.GetColor(CrewAppearancePart.Gloves), to.GetColor(CrewAppearancePart.Gloves), t);
			Color32 boots = Color.Lerp(from.GetColor(CrewAppearancePart.Boots), to.GetColor(CrewAppearancePart.Boots), t);
			Color32 accent = Color.Lerp(from.GetColor(CrewAppearancePart.Accent), to.GetColor(CrewAppearancePart.Accent), t);
			CrewAppearanceState result = new CrewAppearanceState(color, color, helmet, gloves, boots, accent, to.Expression);
			result.Skins = to.Skins;
			result.HairStyle = to.HairStyle;
			return result;
		}

		private static CrewAppearanceState CreateDefaultAppearance()
		{
			return new CrewAppearanceState(PaletteValues[0], PaletteValues[0], DefaultSkinTone, PaletteValues[10], PaletteValues[9], PaletteValues[1], CrewFaceExpression.Neutral);
		}

		private CrewAppearanceState LoadSavedAppearance()
		{
			if (global::RecoveryPrefs.HasKey("NeedleInAHaystack.Appearance.V2"))
			{
				string text = global::RecoveryPrefs.GetString("NeedleInAHaystack.Appearance.V2", string.Empty);
				if (!string.IsNullOrEmpty(text))
				{
					try
					{
						SavedAppearance savedAppearance = JsonUtility.FromJson<SavedAppearance>(text);
						if (savedAppearance != null && TryParse(savedAppearance.top, out var color) && TryParse(savedAppearance.pants, out var color2) && TryParse(savedAppearance.helmet, out var color3) && TryParse(savedAppearance.gloves, out var color4) && TryParse(savedAppearance.boots, out var color5) && TryParse(savedAppearance.accent, out var color6))
						{
							return Normalize(new CrewAppearanceState(color, color2, color3, color4, color5, color6, (CrewFaceExpression)savedAppearance.expression).WithHairStyle((CrewHairStyle)savedAppearance.hair));
						}
					}
					catch (ArgumentException)
					{
					}
				}
			}
			CrewAppearanceState crewAppearanceState = CreateDefaultAppearance();
			int num = Mathf.Clamp(global::RecoveryPrefs.GetInt("NeedleInAHaystack.SuitColor", 0), 0, 3);
			int[] array = new int[4] { 0, 5, 7, 2 };
			Color32 color7 = PaletteValues[array[num]];
			return crewAppearanceState.WithColor(CrewAppearancePart.Top, color7).WithColor(CrewAppearancePart.Pants, color7);
		}

		private static void SaveLocalAppearance(CrewAppearanceState appearance)
		{
			SavedAppearance obj = new SavedAppearance
			{
				top = ToHtml(appearance.GetColor(CrewAppearancePart.Top)),
				pants = ToHtml(appearance.GetColor(CrewAppearancePart.Pants)),
				helmet = ToHtml(appearance.GetColor(CrewAppearancePart.Helmet)),
				gloves = ToHtml(appearance.GetColor(CrewAppearancePart.Gloves)),
				boots = ToHtml(appearance.GetColor(CrewAppearancePart.Boots)),
				accent = ToHtml(appearance.GetColor(CrewAppearancePart.Accent)),
				expression = (int)appearance.Expression,
				hair = (int)appearance.Hair
			};
			global::RecoveryPrefs.SetString("NeedleInAHaystack.Appearance.V2", JsonUtility.ToJson(obj));
		}

		private static CrewAppearanceState Normalize(CrewAppearanceState appearance)
		{
			Color32 color = appearance.GetColor(CrewAppearancePart.Top);
			CrewAppearanceState result = new CrewAppearanceState(color, color, SkinToneValues[FindNearestColorIndex(appearance.GetColor(CrewAppearancePart.Helmet), SkinToneValues)], appearance.GetColor(CrewAppearancePart.Gloves), appearance.GetColor(CrewAppearancePart.Boots), appearance.GetColor(CrewAppearancePart.Accent), appearance.Expression);
			result.Skins = appearance.Skins;
			result.HairStyle = (byte)appearance.Hair;
			for (int i = 0; i < 12; i++)
			{
				result.Skins.Set((SkinTarget)i, appearance.Skins.Get((SkinTarget)i));
			}
			return result;
		}

		private static int FindNearestPaletteIndex(Color32 color)
		{
			return FindNearestColorIndex(color, PaletteValues);
		}

		private static int FindNearestColorIndex(Color32 color, Color32[] palette)
		{
			int result = 0;
			int num = int.MaxValue;
			for (int i = 0; i < palette.Length; i++)
			{
				Color32 color2 = palette[i];
				int num2 = color.r - color2.r;
				int num3 = color.g - color2.g;
				int num4 = color.b - color2.b;
				int num5 = num2 * num2 + num3 * num3 + num4 * num4;
				if (num5 < num)
				{
					result = i;
					num = num5;
				}
			}
			return result;
		}

		private static int WrapIndex(int value, int count)
		{
			return (value % count + count) % count;
		}

		private static Color32 Hex(byte red, byte green, byte blue)
		{
			return new Color32(red, green, blue, byte.MaxValue);
		}

		private static string ToHtml(Color32 color)
		{
			return ColorUtility.ToHtmlStringRGB(color);
		}

		private static bool TryParse(string html, out Color32 color)
		{
			if (ColorUtility.TryParseHtmlString("#" + html, out var color2))
			{
				color = color2;
				color.a = byte.MaxValue;
				return true;
			}
			color = default;
			return false;
		}

		protected override void __initializeVariables()
		{
			if (networkAppearance == null)
			{
				throw new Exception("CrewSuitColor.networkAppearance cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAppearance.Initialize(this);
			__nameNetworkVariable(networkAppearance, "networkAppearance");
			NetworkVariableFields.Add(networkAppearance);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "CrewSuitColor";
		}
	}
}
