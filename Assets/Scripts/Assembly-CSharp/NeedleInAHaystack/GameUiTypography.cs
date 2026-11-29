using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;

namespace NeedleInAHaystack
{
	public static class GameUiTypography
	{
		private static TMP_FontAsset mainFont;

		private static Font sourceFont;

		private static readonly Dictionary<(Material, TMP_FontAsset), Material> Styles = new Dictionary<(Material, TMP_FontAsset), Material>();

		private static readonly Dictionary<Material, Material> StyleOrigins = new Dictionary<Material, Material>();

		private static readonly HashSet<TMP_FontAsset> ConfiguredFallbacks = new HashSet<TMP_FontAsset>();

		private static readonly Dictionary<int, bool> versionLabels = new Dictionary<int, bool>();

		private static readonly HashSet<int> ownFontLabels = new HashSet<int>();

		public static TMP_FontAsset MainFont
		{
			get
			{
				GameLocalizationCatalog catalog = GameLocalization.Catalog;
				TMP_FontAsset tMP_FontAsset = ((catalog != null) ? catalog.Font(GameLocalization.CurrentCode) : null);
				if (mainFont == null)
				{
					mainFont = Resources.Load<TMP_FontAsset>("Main Display SDF");
				}
				TMP_FontAsset tMP_FontAsset2 = ((tMP_FontAsset != null) ? tMP_FontAsset : mainFont);
				if (Application.isPlaying && catalog != null && tMP_FontAsset2 != null && ConfiguredFallbacks.Add(tMP_FontAsset2))
				{
					TMP_FontAsset tMP_FontAsset3 = tMP_FontAsset2;
					if (tMP_FontAsset3.fallbackFontAssetTable == null)
					{
						List<TMP_FontAsset> list = (tMP_FontAsset3.fallbackFontAssetTable = new List<TMP_FontAsset>());
					}
					List<TMP_FontAsset> fallbackFontAssetTable = tMP_FontAsset2.fallbackFontAssetTable;
					TMP_FontAsset tMP_FontAsset4 = ((tMP_FontAsset2 == mainFont) ? catalog.DisplayExtensionFont : null);
					if (tMP_FontAsset4 != null && !fallbackFontAssetTable.Contains(tMP_FontAsset4))
					{
						fallbackFontAssetTable.Insert(0, tMP_FontAsset4);
					}
					TMP_FontAsset tMP_FontAsset5 = ((tMP_FontAsset2 == catalog.ThaiFont) ? catalog.ExtendedLatinFont : null);
					if (tMP_FontAsset5 != null && !fallbackFontAssetTable.Contains(tMP_FontAsset5))
					{
						fallbackFontAssetTable.Insert(0, tMP_FontAsset5);
					}
					TMP_FontAsset[] array = new TMP_FontAsset[6] { catalog.latinFallback, catalog.chineseFont, catalog.japaneseFont, catalog.koreanFont, catalog.ThaiFont, catalog.ExtendedLatinFont };
					foreach (TMP_FontAsset tMP_FontAsset6 in array)
					{
						if (tMP_FontAsset6 != null && tMP_FontAsset6 != tMP_FontAsset2 && !fallbackFontAssetTable.Contains(tMP_FontAsset6))
						{
							fallbackFontAssetTable.Add(tMP_FontAsset6);
						}
					}
				}
				return tMP_FontAsset2;
			}
		}

		public static Font SourceFont
		{
			get
			{
				Font font = ((GameLocalization.Catalog != null) ? GameLocalization.Catalog.Source(GameLocalization.CurrentCode) : null);
				if (sourceFont == null)
				{
					sourceFont = Resources.Load<Font>("LoveYaLikeASister-Regular");
				}
				if (!(font != null))
				{
					return sourceFont;
				}
				return font;
			}
		}

		public static bool IsVersionLabel(TMP_Text text)
		{
			if (text == null)
			{
				return false;
			}
			int instanceID = text.GetInstanceID();
			if (versionLabels.TryGetValue(instanceID, out var value))
			{
				return value;
			}
			if (versionLabels.Count > 4096)
			{
				versionLabels.Clear();
			}
			string name = text.name;
			return versionLabels[instanceID] = name == "Build Version Label" || name == "Version Label" || text.GetComponentInParent<BuildVersionLabel>(includeInactive: true) != null;
		}

		public static void KeepOwnFont(TMP_Text text)
		{
			if (!(text == null))
			{
				if (ownFontLabels.Count > 4096)
				{
					ownFontLabels.Clear();
				}
				ownFontLabels.Add(text.GetInstanceID());
			}
		}

		public static bool Apply(TMP_Text text)
		{
			GameLocalization.Attach(text);
			TMP_FontAsset tMP_FontAsset = MainFont;
			if (text == null || tMP_FontAsset == null || IsVersionLabel(text) || ownFontLabels.Contains(text.GetInstanceID()))
			{
				return false;
			}
			// A cloned UI label can already have the locale font while retaining a
            // template material that samples another font atlas. Font equality
            // alone is therefore not a sufficient reason to skip typography.
            if (text.font == tMP_FontAsset && MaterialMatchesFont(text.fontSharedMaterial, tMP_FontAsset))
            {
                if (GameLocalization.CurrentCode == "th" || GameLocalization.CurrentCode == "my") EnableMarkPositioning(text);
                return false;
            }
            Material material = text.fontSharedMaterial;
			bool num = material != null && text.font != null && material != text.font.material;
			Material value = tMP_FontAsset.material;
			if (num)
			{
				if (StyleOrigins.TryGetValue(material, out var value2))
				{
					material = value2;
				}
				if (!Styles.TryGetValue((material, tMP_FontAsset), out value) || value == null)
				{
					value = new Material(tMP_FontAsset.material)
					{
						name = material.name + " Main UI"
					};
					TMP_MaterialManager.CopyMaterialPresetProperties(material, value);
					Styles[(material, tMP_FontAsset)] = value;
					StyleOrigins[value] = material;
				}
			}
			text.font = tMP_FontAsset;
			text.fontSharedMaterial = value;
			if (GameLocalization.CurrentCode == "th" || GameLocalization.CurrentCode == "my")
			{
				EnableMarkPositioning(text);
			}
			return true;
		}

		public static bool MaterialMatchesFont(Material material, TMP_FontAsset font)
        {
            if (!material || !font || !font.material) return false;
            var expected = font.material;
            return material.mainTexture == font.atlasTexture
                && material.GetFloat("_TextureWidth") == expected.GetFloat("_TextureWidth")
                && material.GetFloat("_TextureHeight") == expected.GetFloat("_TextureHeight")
                && material.GetFloat("_GradientScale") == expected.GetFloat("_GradientScale");
        }

        private static void EnableMarkPositioning(TMP_Text text)
		{
			List<OTL_FeatureTag> fontFeatures = text.fontFeatures;
			if (!fontFeatures.Contains(OTL_FeatureTag.mark) || !fontFeatures.Contains(OTL_FeatureTag.mkmk))
			{
				List<OTL_FeatureTag> list = new List<OTL_FeatureTag>(fontFeatures);
				if (!list.Contains(OTL_FeatureTag.mark))
				{
					list.Add(OTL_FeatureTag.mark);
				}
				if (!list.Contains(OTL_FeatureTag.mkmk))
				{
					list.Add(OTL_FeatureTag.mkmk);
				}
				text.fontFeatures = list;
			}
		}

		public static void Apply(Transform root)
		{
			if (!(root == null))
			{
				TMP_Text[] componentsInChildren = root.GetComponentsInChildren<TMP_Text>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					Apply(componentsInChildren[i]);
				}
			}
		}

		public static void ApplyLegacySkin()
		{
			if (SourceFont != null && GUI.skin.font != SourceFont)
			{
				GUI.skin.font = SourceFont;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Initialize()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneLoaded += OnSceneLoaded;
		}

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				Apply(rootGameObjects[i].transform);
			}
		}
	}
}

