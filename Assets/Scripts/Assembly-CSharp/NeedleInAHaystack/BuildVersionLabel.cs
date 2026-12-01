using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class BuildVersionLabel : MonoBehaviour
	{
		public const string WindowsReleaseVersion = "1.1.18";
		public const string RootName = "Build Version Overlay";

		public const string LabelName = "Build Version Label";

		public const float GameplayBottomInset = 18f;

		public const float MainMenuBottomInset = 18f;

		private const string DiscordControlName = "join_discord";

		private const string LegacyVersionLabelName = "Version Label";

		private const float RightInset = 32f;

		private const float RefreshInterval = 0.5f;

		private static readonly bool InsetsDiffer;

		private static BuildVersionLabel instance;

		private TMP_Text label;

		private float nextRefreshTime;

		public TMP_Text Label => label;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Bootstrap()
		{
			EnsureExists();
		}

		public static BuildVersionLabel EnsureExists()
		{
			if (instance != null)
			{
				return instance;
			}
			instance = Object.FindFirstObjectByType<BuildVersionLabel>(FindObjectsInactive.Include);
			if (instance != null)
			{
				instance.gameObject.SetActive(value: true);
				instance.ConfigureCanvas();
				instance.EnsureLabel();
				instance.RefreshNow();
				return instance;
			}
			GameObject gameObject = new GameObject("Build Version Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			instance = gameObject.AddComponent<BuildVersionLabel>();
			instance.ConfigureCanvas();
			instance.EnsureLabel();
			instance.RefreshNow();
			if (Application.isPlaying)
			{
				Object.DontDestroyOnLoad(gameObject);
			}
			return instance;
		}

		public static string FormatVersion(string version)
		{
			return FormatEditionVersion(version, isPlaytest: false, isDemo: false);
		}

		internal static string FormatEditionVersion(string version, bool isPlaytest, bool isDemo)
		{
			string text = (isDemo ? GameLocalization.Text("DEMO") : (isPlaytest ? GameLocalization.Text("PLAYTEST") : string.Empty));
			if (!string.IsNullOrEmpty(text))
			{
				return "v" + version + " " + text;
			}
			return "v" + version;
		}

		public void RefreshNow()
		{
			EnsureLabel();
			label.enabled = false;
			label.text = FormatVersion(RecoveryIsolation.PlayerRelease ? WindowsReleaseVersion : Application.version);
			ApplyLayout(InsetsDiffer && GameObject.Find("join_discord") != null);
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			ConfigureCanvas();
			EnsureLabel();
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += HandleSceneLoaded;
			RefreshNow();
			if (Application.isPlaying)
			{
				HideLegacyVersionLabel();
			}
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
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
			if (!(Time.unscaledTime < nextRefreshTime))
			{
				nextRefreshTime = Time.unscaledTime + 0.5f;
				RefreshNow();
			}
		}

		private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			RefreshNow();
			HideLegacyVersionLabel();
		}

		private void ConfigureCanvas()
		{
			Canvas component = GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 110;
			component.pixelPerfect = true;
			CanvasScaler component2 = GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1920f, 1080f);
			component2.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
			component2.matchWidthOrHeight = 0.5f;
		}

		private void EnsureLabel()
		{
			if (!(label != null))
			{
				GameObject obj = new GameObject("Build Version Label", typeof(RectTransform));
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				TextMeshProUGUI textMeshProUGUI = obj.AddComponent<TextMeshProUGUI>();
				textMeshProUGUI.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF") ?? TMP_Settings.defaultFontAsset;
				textMeshProUGUI.fontSize = 16f;
				textMeshProUGUI.fontStyle = FontStyles.Normal;
				textMeshProUGUI.alignment = TextAlignmentOptions.BottomRight;
				textMeshProUGUI.color = new Color(0.94f, 0.9f, 0.82f, 0.68f);
				textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
				textMeshProUGUI.overflowMode = TextOverflowModes.Overflow;
				textMeshProUGUI.enableAutoSizing = false;
				textMeshProUGUI.raycastTarget = false;
				RectTransform rectTransform = textMeshProUGUI.rectTransform;
				rectTransform.pivot = new Vector2(1f, 0f);
				rectTransform.sizeDelta = new Vector2(240f, 26f);
				label = textMeshProUGUI;
			}
		}

		private void ApplyLayout(bool discordControlIsActive)
		{
			Rect safeArea = Screen.safeArea;
			float num = Mathf.Max(1f, Screen.width);
			float num2 = Mathf.Max(1f, Screen.height);
			Vector2 vector = new Vector2(Mathf.Clamp01(safeArea.xMax / num), Mathf.Clamp01(safeArea.yMin / num2));
			RectTransform rectTransform = label.rectTransform;
			rectTransform.anchorMin = vector;
			rectTransform.anchorMax = vector;
			rectTransform.anchoredPosition = new Vector2(-32f, discordControlIsActive ? 18f : 18f);
		}

		private static void HideLegacyVersionLabel()
		{
			TMP_Text[] array = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (TMP_Text tMP_Text in array)
			{
				if (!(tMP_Text == null) && !(tMP_Text.name != "Version Label") && !(tMP_Text.GetComponentInParent<ProductionCanvasView>(includeInactive: true) == null))
				{
					tMP_Text.gameObject.SetActive(value: false);
				}
			}
		}
	}
}
