using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class DebugStatsOverlay : MonoBehaviour
	{
		internal enum PingState
		{
			None = 0,
			Host = 1,
			Unknown = 2,
			Close = 3,
			Far = 4,
			VeryFar = 5
		}

		public const string RootName = "Debug Stats Overlay";

		private const float RefreshSeconds = 0.25f;

		private const float FontSize = 19f;

		private const float Padding = 8f;

		private const float GapBelowReadouts = 6f;

		private const int SortingOrder = 32000;

		private const string CloseColor = "#8CE08C";

		private const string FarColor = "#E0C070";

		private const string VeryFarColor = "#F08A6E";

		internal static int PreviewPingForTesting = -1;

		private static DebugStatsOverlay instance;

		private Canvas canvas;

		private Image backdrop;

		private TMP_Text label;

		private int frames;

		private float frameSeconds;

		private float nextRefresh;

		private float smoothedFrameSeconds;

		private string format;

		private string formatLanguage;

		private PingState formatState = (PingState)(-1);

		internal static DebugStatsOverlay Instance => instance;

		internal TMP_Text Label => label;

		internal bool Showing
		{
			get
			{
				if (canvas != null)
				{
					return canvas.enabled;
				}
				return false;
			}
		}

		internal static float StackHeight
		{
			get
			{
				if (!(instance != null) || !instance.Showing || !(instance.backdrop != null))
				{
					return 0f;
				}
				return instance.backdrop.rectTransform.sizeDelta.y + 6f;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
			PreviewPingForTesting = -1;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Bootstrap()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Debug Stats Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
				instance = obj.AddComponent<DebugStatsOverlay>();
				UnityEngine.Object.DontDestroyOnLoad(obj);
			}
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			canvas = GetComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 32000;
			canvas.enabled = false;
			CanvasScaler component = GetComponent<CanvasScaler>();
			component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component.referenceResolution = new Vector2(1920f, 1080f);
			component.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
			component.matchWidthOrHeight = 0.5f;
			backdrop = new GameObject("Debug Stats Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			backdrop.transform.SetParent(base.transform, worldPositionStays: false);
			backdrop.color = new Color(0f, 0f, 0f, 0.55f);
			backdrop.raycastTarget = false;
			Corner(backdrop.rectTransform);
			TextMeshProUGUI textMeshProUGUI = new GameObject("Debug Stats Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.transform.SetParent(backdrop.transform, worldPositionStays: false);
			textMeshProUGUI.fontSize = 19f;
			textMeshProUGUI.fontStyle = FontStyles.Normal;
			textMeshProUGUI.color = new Color(0.96f, 0.96f, 0.96f, 1f);
			textMeshProUGUI.alignment = TextAlignmentOptions.TopRight;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.overflowMode = TextOverflowModes.Overflow;
			textMeshProUGUI.enableAutoSizing = false;
			textMeshProUGUI.richText = true;
			textMeshProUGUI.raycastTarget = false;
			RectTransform rectTransform = textMeshProUGUI.rectTransform;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			rectTransform.offsetMin = new Vector2(8f, 4f);
			rectTransform.offsetMax = new Vector2(-8f, -4f);
			GameLocalization.KeepOriginal(textMeshProUGUI);
			GameUiTypography.KeepOwnFont(textMeshProUGUI);
			List<OTL_FeatureTag> list = new List<OTL_FeatureTag>(textMeshProUGUI.fontFeatures);
			if (!list.Contains(OTL_FeatureTag.mark))
			{
				list.Add(OTL_FeatureTag.mark);
			}
			if (!list.Contains(OTL_FeatureTag.mkmk))
			{
				list.Add(OTL_FeatureTag.mkmk);
			}
			textMeshProUGUI.fontFeatures = list;
			label = textMeshProUGUI;
		}

		private static void Corner(RectTransform rect)
		{
			Vector2 vector = (rect.pivot = Vector2.one);
			Vector2 anchorMin = (rect.anchorMax = vector);
			rect.anchorMin = anchorMin;
			rect.anchoredPosition = ProductionCanvasView.TopRightStack;
		}

		private void OnDestroy()
		{
			if (instance == this)
			{
				instance = null;
			}
		}

		private void Update()
		{
			bool flag = Wanted();
			if (canvas.enabled != flag)
			{
				canvas.enabled = flag;
				frames = 0;
				frameSeconds = 0f;
				smoothedFrameSeconds = 0f;
				nextRefresh = 0f;
			}
			if (flag)
			{
				Vector2 vector = ProductionCanvasView.TopRightStack - new Vector2(0f, 6f);
				if (backdrop.rectTransform.anchoredPosition != vector)
				{
					backdrop.rectTransform.anchoredPosition = vector;
				}
				frames++;
				frameSeconds += Time.unscaledDeltaTime;
				float unscaledTime = Time.unscaledTime;
				if (!(unscaledTime < nextRefresh) && frames != 0 && !(frameSeconds <= 0f))
				{
					nextRefresh = unscaledTime + 0.25f;
					float num = frameSeconds / (float)frames;
					frames = 0;
					frameSeconds = 0f;
					smoothedFrameSeconds = ((smoothedFrameSeconds <= 0f) ? num : Mathf.Lerp(smoothedFrameSeconds, num, 0.5f));
					int num2 = Ping(out var state);
					EnsureFormat(state);
					label.SetText(format, 1f / smoothedFrameSeconds, smoothedFrameSeconds * 1000f, num2);
				}
			}
		}

		private static bool Wanted()
		{
			LocalGameSettings localGameSettings = LocalPauseSettingsService.Instance?.EffectiveSettings;
			if (localGameSettings == null || !localGameSettings.debugStats)
			{
				return false;
			}
			if (!FilmCameraController.IsActive && !MarketingStagingController.IsActive && !DevAdminPanel.HideGameplayHud)
			{
				return !NeedleVictoryCinematic.IsPlaying;
			}
			return false;
		}

		internal static int Ping(out PingState state)
		{
			if (PreviewPingForTesting >= 0)
			{
				state = Category(PreviewPingForTesting);
				return PreviewPingForTesting;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				state = PingState.None;
				return 0;
			}
			if (singleton.IsServer)
			{
				state = PingState.Host;
				return 0;
			}
			if (!singleton.IsConnectedClient)
			{
				state = PingState.Unknown;
				return 0;
			}
			ulong num = 0uL;
			try
			{
				NetworkTransport networkTransport = singleton.NetworkConfig?.NetworkTransport;
				if (networkTransport != null)
				{
					num = networkTransport.GetCurrentRtt(networkTransport.ServerClientId);
				}
			}
			catch (Exception)
			{
				num = 0uL;
			}
			int num2 = (int)((num != 0 && num < int.MaxValue) ? num : 0);
			state = ((num2 > 0) ? Category(num2) : PingState.Unknown);
			return num2;
		}

		internal static PingState Category(int ms)
		{
			return JoinLobbyFilters.LatencyOf(ms) switch
			{
				2 => PingState.Far, 
				1 => PingState.Close, 
				_ => PingState.VeryFar, 
			};
		}

		private void EnsureFormat(PingState state)
		{
			string currentCode = GameLocalization.CurrentCode;
			if (format == null || state != formatState || !(currentCode == formatLanguage))
			{
				if (currentCode != formatLanguage)
				{
					TMP_FontAsset tMP_FontAsset = PlainFont(currentCode);
					label.font = tMP_FontAsset;
					label.fontSharedMaterial = tMP_FontAsset.material;
				}
				formatState = state;
				formatLanguage = currentCode;
				format = Format(state);
				Vector2 preferredValues = label.GetPreferredValues(format.Replace("{0:0}", "888").Replace("{1:1}", "88.8").Replace("{2:0}", "888"));
				backdrop.rectTransform.sizeDelta = new Vector2(preferredValues.x + 16f, preferredValues.y + 8f);
			}
		}

		internal static string Format(PingState state)
		{
			string text = GameLocalization.Text("{0} FPS ({1} ms)").Replace("{0}", "{0:0}").Replace("{1}", "{1:1}");
			string text2 = state switch
			{
				PingState.None => null, 
				PingState.Host => GameLocalization.Text("Ping: host"), 
				PingState.Unknown => GameLocalization.Text("Ping") + " -", 
				_ => "<color=" + state switch
				{
					PingState.Far => "#E0C070", 
					PingState.Close => "#8CE08C", 
					_ => "#F08A6E", 
				} + ">" + GameLocalization.Text("Ping {0} ms").Replace("{0}", "{2:0}") + "</color>", 
			};
			if (text2 != null)
			{
				return text + "\n" + text2;
			}
			return text;
		}

		private static TMP_FontAsset PlainFont(string language)
		{
			GameLocalizationCatalog catalog = GameLocalization.Catalog;
			TMP_FontAsset tMP_FontAsset = null;
			if (catalog != null)
			{
				TMP_FontAsset tMP_FontAsset2;
				switch (language)
				{
				default:
					tMP_FontAsset2 = catalog.ExtendedLatinFont;
					break;
				case "zh-Hans":
				case "zh-Hant":
				case "ja":
				case "ko":
				case "th":
					tMP_FontAsset2 = catalog.Font(language);
					break;
				}
				tMP_FontAsset = tMP_FontAsset2;
			}
			TMP_FontAsset tMP_FontAsset3;
			if (!(tMP_FontAsset != null))
			{
				tMP_FontAsset3 = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
				if ((object)tMP_FontAsset3 == null)
				{
					return TMP_Settings.defaultFontAsset;
				}
			}
			else
			{
				tMP_FontAsset3 = tMP_FontAsset;
			}
			return tMP_FontAsset3;
		}
	}
}
