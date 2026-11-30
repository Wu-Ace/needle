using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class DevAdminPanel : MonoBehaviour
	{
		private enum Page
		{
			Crew = 0,
			Weather = 1,
			Spawning = 2,
			Debug = 3,
			Recording = 4
		}

		private CrewSuitColor marketingSuit;

		private int marketingPart;

		private static readonly CrewAppearancePart[] MarketingParts = new CrewAppearancePart[5]
		{
			CrewAppearancePart.Top,
			CrewAppearancePart.Helmet,
			CrewAppearancePart.Gloves,
			CrewAppearancePart.Boots,
			CrewAppearancePart.Accent
		};

		private static readonly SkinTarget[] MarketingSkinTargets = new SkinTarget[5]
		{
			SkinTarget.Jumpsuit,
			SkinTarget.Hair,
			SkinTarget.Gloves,
			SkinTarget.Boots,
			SkinTarget.Strap
		};

		private static readonly string[] MarketingPartNames = new string[5] { "Jumpsuit", "Head", "Gloves", "Boots", "Strap" };

		private bool automationDebug;

		private bool automationLock;

		private bool automationGeometry = true;

		private HayInventoryWorldItem inspectedAutomation;

		private float nextAutomationPoll;

		private readonly List<LineRenderer> automationLines = new List<LineRenderer>();

		private Material automationDebugMaterial;

		private string automationReport = "";

		private int needleKindPick = 46;

		private int needleRarityPick = 1;

		private readonly int[] needleBoardScratch = new int[NeedleTypeCatalog.Count];

		private const string NeedleToolsOffText = "Off: this run is not in Free Play. Needle kinds and the needle board are Free Play's: start a Chill or Endless farm (Free Play from the start), or finish this run and continue the farm in Free Play.";

		private const string FreePlayOnlyCaption = " (Free Play only)";

		private List<AdminSpawnEntry> spawnAnyCatalog;

		private AdminSpawnCategory spawnAnyCategory;

		private int spawnAnyArgument = -1;

		private static readonly Color Fill = new Color(0.025f, 0.032f, 0.044f, 0.88f);

		private static readonly Color Muted = new Color(0.9f, 0.85f, 0.78f, 0.85f);

		private static readonly Color Accent = new Color(0.784f, 0.18f, 0.165f, 1f);

		private readonly List<Action> refreshBindings = new List<Action>();

		private readonly List<Button> tabs = new List<Button>();

		private bool open;

		private GameObject panelRoot;

		private RectTransform content;

		private ScrollRect scroll;

		private TMP_FontAsset font;

		private ProductionCanvasView settingsStyle;

		private Material settingsLabelMaterial;

		private Material settingsFontMaterialReference;

		private Canvas underlyingCanvas;

		private bool underlyingCanvasWasEnabled;

		private bool underlyingCanvasHidden;

		private TMP_Text peerLabel;

		private Page page;

		private float nextRefresh;

		private float windPowerSlider = 0.4f;

		private NetworkLevelTimer sharedClock;

		private string crewFundsInput = "1000";

		private string status = string.Empty;

		private Transform feedbackRow;

		private Transform pressedRow;

		private Transform statusRow;

		private const float DisabledAlpha = 0.45f;

		private CampaignVanHub commandHub;

		private BuriedFindType selectedBuriedFindType;

		private static bool NeedleToolsAvailable
		{
			get
			{
				if (CanCommand && HaystackDirector.ActiveLocalDirector != null)
				{
					return HaystackDirector.ActiveLocalDirector.IsFreePlay;
				}
				return false;
			}
		}

		private static bool HayBoard
		{
			get
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.IsSpawned)
				{
					return activeLocalDirector.IsNeedleStack;
				}
				return false;
			}
		}

		private static int PickableKinds
		{
			get
			{
				if (!HayBoard)
				{
					return NeedleTypeCatalog.Count;
				}
				return 47;
			}
		}

		private int PickedKind => Mathf.Min(needleKindPick, PickableKinds - 1);

		private static bool NeedleToolsOffOutsideFreePlay
		{
			get
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (CanCommand && activeLocalDirector != null && activeLocalDirector.IsSpawned)
				{
					return !activeLocalDirector.IsFreePlay;
				}
				return false;
			}
		}

		public bool IsOpen => open;

		public static bool IsLocalOpen { get; private set; }

		public static bool HideGameplayHud { get; private set; }

		public static bool ShowHayCollisionDebug { get; private set; }

		public static bool ShowHayInteractionDebug { get; private set; }

		public static bool ShowNeedleXrayDebug { get; private set; }

		public static bool ShowBuriedFindXrayDebug { get; private set; }

		public static bool ShowBuriedFindList { get; private set; }

		public static bool HideHayDomeVisuals { get; private set; }

		public static bool ShowToolRangeDebug { get; private set; }

		private static bool IsServer
		{
			get
			{
				if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
				{
					return NetworkManager.Singleton.IsServer;
				}
				return false;
			}
		}

		private static bool Online
		{
			get
			{
				if (NetworkManager.Singleton != null)
				{
					return NetworkManager.Singleton.IsListening;
				}
				return false;
			}
		}

		private static bool CanCommand
		{
			get
			{
				if (Online && DeveloperAccessPolicy.AreDeveloperSettingsAvailable && CampaignVanHub.Active != null)
				{
					return CampaignVanHub.Active.IsSpawned;
				}
				return false;
			}
		}

		private static bool CanTune
		{
			get
			{
				if (Online)
				{
					return CanCommand;
				}
				return true;
			}
		}

		private static bool CanSpawn
		{
			get
			{
				if (CanCommand && LocalPlayer != null)
				{
					return HaystackDirector.ActiveLocalDirector != null;
				}
				return false;
			}
		}

		private static PhysicsPlayerController LocalPlayer
		{
			get
			{
				if (!(NetworkManager.Singleton != null) || !Online || !(NetworkManager.Singleton.LocalClient?.PlayerObject != null))
				{
					return null;
				}
				return NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
			}
		}

		private void BuildLocalAppearanceControls()
		{
			Section(GameLocalization.Text("Local appearance"), GameLocalization.Text("Visible only to you."));
			if (!Available())
			{
				marketingSuit = Players().FirstOrDefault();
			}
			WardrobeColorPicker picker = null;
			LocalAppearanceChoice("Player", () => Available() ? (marketingSuit.GetComponent<NetworkPlayerNameTag>()?.DisplayName ?? GameLocalization.Format("Player {0}", marketingSuit.OwnerClientId + 1)) : GameLocalization.Text("No players"), ChoosePlayer, () => Online);
			LocalAppearanceChoice("Body part", () => GameLocalization.Text(MarketingPartNames[marketingPart]), (int direction) =>
			{
				marketingPart = (marketingPart + direction + MarketingParts.Length) % MarketingParts.Length;
				SyncPicker();
			}, Available);
			if (settingsStyle != null && settingsStyle.WardrobeColorPicker != null)
			{
				RectTransform parent = Row("Local wardrobe palette", 250f);
				picker = UnityEngine.Object.Instantiate(settingsStyle.WardrobeColorPicker, parent);
				RectTransform obj = (RectTransform)picker.transform;
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				obj.offsetMin = new Vector2(8f, 8f);
				obj.offsetMax = new Vector2(-8f, -8f);
				obj.localScale = Vector3.one;
				picker.gameObject.SetActive(value: true);
				picker.ColorChanged += (Color32 color) =>
				{
					if (Available() && DeveloperAccessPolicy.AreDeveloperSettingsAvailable)
					{
						marketingSuit.SetLocalViewAppearance(marketingSuit.CurrentAppearance.WithColor(MarketingParts[marketingPart], color));
					}
				};
				SyncPicker();
				refreshBindings.Add(() =>
				{
					picker.gameObject.SetActive(Available());
				});
			}
			LocalAppearanceChoice("Expression", () => (!Available()) ? GameLocalization.Text("No players") : GameLocalization.Text(marketingSuit.CurrentFaceExpression.ToString()), (int direction) =>
			{
				int num = ((int)marketingSuit.CurrentFaceExpression + direction + 5) % 5;
				marketingSuit.SetLocalViewAppearance(marketingSuit.CurrentAppearance.WithExpression((CrewFaceExpression)num));
			}, Available);
			LocalAppearanceChoice("Skin", () => (!Available()) ? GameLocalization.Text("No players") : SkinCatalog.Name(marketingSuit.CurrentAppearance.Skins.Get(MarketingSkinTargets[marketingPart])), (int direction) =>
			{
				CrewAppearanceState currentAppearance = marketingSuit.CurrentAppearance;
				SkinTarget target = MarketingSkinTargets[marketingPart];
				uint num = currentAppearance.Skins.Get(target);
				uint num2 = (uint)(((int)SkinCatalog.Pattern(num) + direction + 9) % 9);
				uint num3 = num >> 8;
				if (num3 == 0)
				{
					num3 = 7428674u;
				}
				int num4;
				switch (num2)
				{
				case 0u:
				case 1u:
				case 2u:
					num4 = 0;
					break;
				case 3u:
				case 4u:
					num4 = 1;
					break;
				case 5u:
				case 6u:
					num4 = 2;
					break;
				default:
					num4 = 3;
					break;
				}
				uint num5 = (uint)num4;
				currentAppearance.Skins.Set(target, (num2 != 0) ? ((num3 << 8) | (num5 << 4) | num2) : 0u);
				marketingSuit.SetLocalViewAppearance(currentAppearance);
			}, Available);
			RectTransform row = Actions();
			ActionButton(row, GameLocalization.Text("Restore player appearance"), () =>
			{
				marketingSuit.ClearLocalViewAppearance();
				SyncPicker();
			}, Available);
			ActionButton(row, GameLocalization.Text("Restore all appearances"), () =>
			{
				CrewSuitColor[] array = Players();
				for (int i = 0; i < array.Length; i++)
				{
					array[i].ClearLocalViewAppearance();
				}
				SyncPicker();
			}, () => Online);
			bool Available()
			{
				if (marketingSuit != null)
				{
					return marketingSuit.IsSpawned;
				}
				return false;
			}
			void ChoosePlayer(int direction)
			{
				CrewSuitColor[] array = Players();
				if (array.Length == 0)
				{
					marketingSuit = null;
				}
				else
				{
					int num = Array.IndexOf(array, marketingSuit);
					marketingSuit = array[(num + direction + array.Length) % array.Length];
					SyncPicker();
				}
			}
			static CrewSuitColor[] Players()
			{
				return (from suit in UnityEngine.Object.FindObjectsByType<CrewSuitColor>(FindObjectsSortMode.None)
					where suit.IsSpawned
					orderby suit.OwnerClientId
					select suit).ToArray();
			}
			void SyncPicker()
			{
				if (picker != null && Available())
				{
					picker.SetColorWithoutNotify(marketingSuit.CurrentAppearance.GetColor(MarketingParts[marketingPart]));
				}
			}
		}

		private void LocalAppearanceChoice(string label, Func<string> value, Action<int> choose, Func<bool> available)
		{
			Section(GameLocalization.Text(label), "", 42f);
			RectTransform row = Actions();
			ActionButton(row, GameLocalization.Text("Previous"), () =>
			{
				choose(-1);
			}, available);
			Button button = ActionButton(row, value(), () =>
			{
				choose(1);
			}, available);
			TMP_Text text = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			refreshBindings.Add(() =>
			{
				text.text = value();
			});
			ActionButton(row, GameLocalization.Text("Next"), () =>
			{
				choose(1);
			}, available);
		}

		private void BuildAutomationDiagnostics()
		{
			ToggleRow(GameLocalization.Text("Arm and drone diagnostics"), () => automationDebug, (bool v) =>
			{
				automationDebug = v;
			});
			ToggleRow(GameLocalization.Text("Lock inspected machine"), () => automationLock, (bool v) =>
			{
				automationLock = v;
			});
			ToggleRow(GameLocalization.Text("Show reach, route and last blocker"), () => automationGeometry, (bool v) =>
			{
				automationGeometry = v;
			});
			TMP_Text details = Section(GameLocalization.Text("Automation diagnostics"), "", 270f);
			ActionButton(Actions(), GameLocalization.Text("Copy diagnostic report"), () =>
			{
				GUIUtility.systemCopyBuffer = automationReport;
			});
			refreshBindings.Add(() =>
			{
				details.text = ((automationReport.Length == 0) ? GameLocalization.Text("Enable diagnostics, then look at an arm or drone. Host diagnostics update twice per second.") : automationReport);
			});
		}

		private void UpdateAutomationDiagnostics()
		{
			bool flag = automationDebug && DeveloperAccessPolicy.AreDeveloperSettingsAvailable;
			if (!flag || !automationGeometry)
			{
				foreach (LineRenderer automationLine in automationLines)
				{
					if (automationLine != null)
					{
						automationLine.enabled = false;
					}
				}
			}
			if (!flag || Time.unscaledTime < nextAutomationPoll)
			{
				return;
			}
			nextAutomationPoll = Time.unscaledTime + 0.55f;
			foreach (LineRenderer automationLine2 in automationLines)
			{
				if (automationLine2 != null)
				{
					automationLine2.enabled = false;
				}
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			Camera main = Camera.main;
			if (activeLocalDirector == null || main == null)
			{
				return;
			}
			if ((!automationLock && !open) || inspectedAutomation == null)
			{
				float num = 0.94f;
				HayInventoryWorldItem hayInventoryWorldItem = null;
				foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
				{
					if (activeInstance == null || !activeInstance.IsSpawned || !activeInstance.ToolActive || !AutomationBalance.IsHarvester(activeInstance.Tool))
					{
						continue;
					}
					Vector3 vector = activeInstance.transform.position + Vector3.up - main.transform.position;
					if (!(vector.sqrMagnitude > 10000f))
					{
						float num2 = Vector3.Dot(main.transform.forward, vector.normalized);
						if (num2 > num)
						{
							num = num2;
							hayInventoryWorldItem = activeInstance;
						}
					}
				}
				if (hayInventoryWorldItem != null)
				{
					inspectedAutomation = hayInventoryWorldItem;
				}
			}
			if (inspectedAutomation == null || !inspectedAutomation.IsSpawned)
			{
				return;
			}
			activeLocalDirector.RequestAutomationDiagnostic(inspectedAutomation.DropId);
			AutomationDiagnosticSnapshot localAutomationDiagnostic = activeLocalDirector.LocalAutomationDiagnostic;
			automationReport = $"{AutomationBalance.Name(inspectedAutomation.Tool)} #{inspectedAutomation.DropId}\n{activeLocalDirector.AutomationStatus(inspectedAutomation)}";
			if (localAutomationDiagnostic != null && localAutomationDiagnostic.id == inspectedAutomation.DropId)
			{
				automationReport = automationReport + "\n" + GameLocalization.Format("Level {0} | Reach {1:0.0} m | Speed {2:0.00}x | Cargo {3}", localAutomationDiagnostic.level, localAutomationDiagnostic.reach, localAutomationDiagnostic.speed, localAutomationDiagnostic.cargo);
				automationReport = automationReport + "\n" + GameLocalization.Format("Phase {0} | Receiver #{1} | Route {2:0}% | Retry {3:0.0}s", localAutomationDiagnostic.phase, localAutomationDiagnostic.receiver, localAutomationDiagnostic.routeProgress * 100f, localAutomationDiagnostic.retrySeconds);
				automationReport = automationReport + "\n" + GameLocalization.Format("Last search: {0} rays, {1} misses, {2} empty, {3} reserved, {4} blocked routes", localAutomationDiagnostic.scanned, localAutomationDiagnostic.surfaceMisses, localAutomationDiagnostic.strandMisses, localAutomationDiagnostic.reserved, localAutomationDiagnostic.rejectedRoutes);
				automationReport = automationReport + "\n" + GameLocalization.Format("Last route rejection: {0} | Collider: {1}", localAutomationDiagnostic.rejection, localAutomationDiagnostic.blocker);
				if (automationGeometry)
				{
					DrawAutomationGeometry(localAutomationDiagnostic);
				}
			}
		}

		private void DrawAutomationGeometry(AutomationDiagnosticSnapshot data)
		{
			for (int i = 0; i < 3; i++)
			{
				LineRenderer lineRenderer = Line(i, Color.cyan, 49);
				for (int j = 0; j <= 48; j++)
				{
					float f = (float)j * MathF.PI * 2f / 48f;
					Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
					if (i == 1)
					{
						vector = new Vector3(vector.x, vector.z, 0f);
					}
					if (i == 2)
					{
						vector = new Vector3(0f, vector.x, vector.z);
					}
					lineRenderer.SetPosition(j, data.origin + vector * data.reach);
				}
			}
			LineRenderer lineRenderer2 = Line(3, Color.yellow, 33);
			AutomationFlightState automation = inspectedAutomation.Automation;
			for (int k = 0; k <= 32; k++)
			{
				lineRenderer2.SetPosition(k, (automation.Phase == 0) ? data.origin : ((inspectedAutomation.Tool == HayTool.Drone) ? AutomationMotion.DronePosition(automation, (float)k / 32f) : AutomationMotion.ArmPosition(automation, (float)k / 32f)));
			}
			LineRenderer lineRenderer3 = Line(4, Color.red, 16);
			int[] array = new int[16]
			{
				0, 1, 3, 2, 0, 4, 5, 1, 5, 7,
				3, 7, 6, 2, 6, 4
			};
			for (int l = 0; l < array.Length; l++)
			{
				int num = array[l];
				lineRenderer3.SetPosition(l, data.blockerCenter + Vector3.Scale(data.blockerSize * 0.5f, new Vector3(((num & 1) != 0) ? 1 : (-1), ((num & 2) != 0) ? 1 : (-1), ((num & 4) != 0) ? 1 : (-1))));
			}
			lineRenderer3.enabled = data.blockerSize != Vector3.zero;
			LineRenderer Line(int index, Color color, int count)
			{
				while (automationLines.Count <= index)
				{
					GameObject obj = new GameObject("Automation diagnostic overlay");
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					obj.layer = Mathf.Max(0, LayerMask.NameToLayer("OwnerViewmodel"));
					LineRenderer lineRenderer4 = obj.AddComponent<LineRenderer>();
					lineRenderer4.useWorldSpace = true;
					float startWidth = (lineRenderer4.endWidth = 0.025f);
					lineRenderer4.startWidth = startWidth;
					lineRenderer4.shadowCastingMode = ShadowCastingMode.Off;
					if (automationDebugMaterial == null)
					{
						automationDebugMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
					}
					lineRenderer4.sharedMaterial = automationDebugMaterial;
					automationLines.Add(lineRenderer4);
				}
				LineRenderer lineRenderer5 = automationLines[index];
				lineRenderer5.enabled = true;
				lineRenderer5.positionCount = count;
				MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
				materialPropertyBlock.SetColor("_BaseColor", color);
				lineRenderer5.SetPropertyBlock(materialPropertyBlock);
				return lineRenderer5;
			}
		}

		private void BuildCraneAdmin()
		{
			TMP_Text lines = Section("CRANE", "", 110f);
			refreshBindings.Add(() =>
			{
				lines.text = DescribeCraneLines(HaystackDirector.ActiveLocalDirector);
			});
			ActionButton(Actions(), "Give every crane line its top level", () =>
			{
				Submit(AdminCommand.MaxCraneLines, 1);
			}, () => CanCommand && HaystackDirector.ActiveLocalDirector != null && HaystackDirector.ActiveLocalDirector.AllowsTool(HayTool.Crane));
		}

		private static string DescribeCraneLines(HaystackDirector director)
		{
			return ((director == null || !director.IsSpawned) ? "No run is loaded." : ("Crew levels: grab " + Level(53) + ", speed " + Level(54) + ", reach " + Level(55) + ", height " + Level(56) + ", automation " + Level(57) + ".")) + "\nThe crane and its two markers are in Spawn any object (Machines and structures). Bars the run from the leaderboards.";
			string Level(int category)
			{
				return $"{director.StatLevel(category)}/{StatUpgradeCatalog.Maximum(category)}";
			}
		}

		private void BuildNeedleCollectionAdmin()
		{
			TMP_Text about = Section("NEEDLE COLLECTION", "Free Play only. Spawned needles and board fills count like placed needles (perk points follow) and bar the run from the leaderboards.", 110f);
			refreshBindings.Add(() =>
			{
				about.text = (NeedleToolsOffOutsideFreePlay ? "Off: this run is not in Free Play. Needle kinds and the needle board are Free Play's: start a Chill or Endless farm (Free Play from the start), or finish this run and continue the farm in Free Play." : "Free Play only. Spawned needles and board fills count like placed needles (perk points follow) and bar the run from the leaderboards.");
			});
			TMP_Text board = Section("NEEDLE BOARD", "", 150f);
			refreshBindings.Add(() =>
			{
				board.text = DescribeNeedleBoard(HaystackDirector.ActiveLocalDirector);
			});
			CycleRow("Needle kind", NeedleKindLabel, () =>
			{
				StepNeedleKind(1);
			});
			RectTransform row = Actions();
			ActionButton(row, "Previous kind", () =>
			{
				StepNeedleKind(-1);
			});
			ActionButton(row, "Back 10 kinds", () =>
			{
				StepNeedleKind(-10);
			});
			ActionButton(row, "Forward 10 kinds", () =>
			{
				StepNeedleKind(10);
			});
			ActionButton(row, "Next missing kind", StepToMissingNeedleKind, () => HaystackDirector.ActiveLocalDirector != null);
			CycleRow("Needle rarity", () => AdminNeedleBoardPolicy.RarityNames[needleRarityPick], () =>
			{
				needleRarityPick = (needleRarityPick + 1) % 4;
			});
			Button button = ActionButton(Actions(), "Spawn picked needle", () =>
			{
				Submit(AdminCommand.SpawnNeedleKind, AdminNeedleBoardPolicy.NeedleArgument(PickedKind, needleRarityPick));
			}, () => CanSpawn && NeedleToolsAvailable);
			TMP_Text caption = button.GetComponentInChildren<TMP_Text>();
			refreshBindings.Add(() =>
			{
				UiTitleCase.Apply(caption, "Spawn " + AdminNeedleBoardPolicy.RarityNames[needleRarityPick] + " " + AdminNeedleBoardPolicy.KindNameFor(PickedKind, HayBoard) + (NeedleToolsOffOutsideFreePlay ? " (Free Play only)" : ""));
			});
			TMP_Text help = Section("BOARD SHORTCUTS", "A fill puts one Common needle of every missing kind on the board. \"But one\" leaves out the picked kind when it is missing there, else the last missing kind. Taking back removes only what the fills added on this haystack, never the crew's own needles; after a reload or a new haystack the fills stay in the save.", 150f);
			refreshBindings.Add(() =>
			{
				help.text = (NeedleToolsOffOutsideFreePlay ? "Off: this run is not in Free Play. Needle kinds and the needle board are Free Play's: start a Chill or Endless farm (Free Play from the start), or finish this run and continue the farm in Free Play." : "A fill puts one Common needle of every missing kind on the board. \"But one\" leaves out the picked kind when it is missing there, else the last missing kind. Taking back removes only what the fills added on this haystack, never the crew's own needles; after a reload or a new haystack the fills stay in the save.");
			});
			row = Actions();
			BoardButton(row, "Fill first board but one", AdminNeedleBoardAction.FillFirstBoardButOne);
			BoardButton(row, "Fill first board", AdminNeedleBoardAction.FillFirstBoard);
			row = Actions();
			BoardButton(row, "Fill every kind but one", AdminNeedleBoardAction.FillAllButOne);
			BoardButton(row, "Take back admin fills", AdminNeedleBoardAction.TakeBackFills);
		}

		private void BoardButton(RectTransform row, string label, AdminNeedleBoardAction action)
		{
			Button button = ActionButton(row, label, () =>
			{
				SubmitNeedleBoard(action);
			}, () => NeedleToolsAvailable);
			TMP_Text caption = button.GetComponentInChildren<TMP_Text>();
			refreshBindings.Add(() =>
			{
				UiTitleCase.Apply(caption, label + (NeedleToolsOffOutsideFreePlay ? " (Free Play only)" : ""));
			});
		}

		private void SubmitNeedleBoard(AdminNeedleBoardAction action)
		{
			Submit(AdminCommand.NeedleBoard, AdminNeedleBoardPolicy.BoardArgument(action, PickedKind));
		}

		private void StepNeedleKind(int step)
		{
			int pickableKinds = PickableKinds;
			needleKindPick = ((PickedKind + step) % pickableKinds + pickableKinds) % pickableKinds;
		}

		private void StepToMissingNeedleKind()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null)
			{
				return;
			}
			activeLocalDirector.CopyDepositedNeedleTypes(needleBoardScratch);
			int pickableKinds = PickableKinds;
			for (int i = 1; i <= pickableKinds; i++)
			{
				int kind = (PickedKind + i) % pickableKinds;
				if (!AdminNeedleBoardPolicy.OnBoard(needleBoardScratch, kind))
				{
					needleKindPick = kind;
					return;
				}
			}
			status = "Every kind is on the board.";
		}

		private string NeedleKindLabel()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			int pickedKind = PickedKind;
			string text = $"#{pickedKind} {AdminNeedleBoardPolicy.KindNameFor(pickedKind, HayBoard)}" + (HayBoard ? " (hay board)" : (NeedleTypeCatalog.IsExpandedType(pickedKind) ? " (expanded board)" : ""));
			if (activeLocalDirector == null || !activeLocalDirector.IsSpawned)
			{
				return text;
			}
			activeLocalDirector.CopyDepositedNeedleTypes(needleBoardScratch);
			return text + (AdminNeedleBoardPolicy.OnBoard(needleBoardScratch, pickedKind) ? ", on the board" : ", missing");
		}

		private string DescribeNeedleBoard(HaystackDirector director)
		{
			if (director == null || !director.IsSpawned)
			{
				return "No run is loaded.";
			}
			if (!director.IsFreePlay)
			{
				return "Needle kinds and the needle board are Free Play's: this run is not in Free Play.";
			}
			director.CopyDepositedNeedleTypes(needleBoardScratch);
			bool isNeedleStack = director.IsNeedleStack;
			int pickedKind = PickedKind;
			int num = NeedleCollectionPolicy.BoardTypeCountFor(needleBoardScratch, isNeedleStack);
			int num2 = num - AdminNeedleBoardPolicy.KindsOnBoard(needleBoardScratch, 0, num);
			int needleNewKindInstinctPercent = director.NeedleNewKindInstinctPercent;
			double num3 = AdminNeedleBoardPolicy.NewKindChanceOnBoard(needleBoardScratch, needleNewKindInstinctPercent, pickedKind, num, out var kindChance);
			string text = (isNeedleStack ? "special hay" : "needle");
			return AdminNeedleBoardPolicy.DescribeBoardFor(needleBoardScratch, isNeedleStack) + "\n" + string.Format("{0} placed: {1:N0}   Perk points to spend: {2}\n", isNeedleStack ? "Special hay" : "Needles", director.NeedlePerkScore, director.AvailableNeedlePerks) + string.Format("Next {0}'s first {1}: {2:0.##}% a new kind ({3} missing, Collector's instinct +{4}%)\n", isNeedleStack ? "needle stack" : "haystack", text, num3 * 100.0, num2, needleNewKindInstinctPercent) + string.Format("Picked kind, {0}: {1:0.###}% of {2}", AdminNeedleBoardPolicy.KindNameFor(pickedKind, isNeedleStack), kindChance * 100.0, isNeedleStack ? "special hay" : "needles") + ((kindChance <= 0.0 && pickedKind >= num) ? " (not rolled until the board grows)" : "");
		}

		private void BuildSpawnAnyObject()
		{
			if (spawnAnyCatalog == null)
			{
				spawnAnyCatalog = AdminSpawnCatalog.Build(FullGameToolPolicy.Allows, FullGameFeatures.Enabled);
			}
			if (!HasSpawnAnyEntries(spawnAnyCategory))
			{
				StepSpawnAnyCategory();
			}
			Section("SPAWN ANY OBJECT", "Pick a category and an object, then spawn one in front of you. Machines and structures arrive as blueprints to place. Bars the run from the leaderboards.", 110f);
			CycleRow("Category", () => AdminSpawnCatalog.CategoryName(spawnAnyCategory), StepSpawnAnyCategory);
			CycleRow("Object", () => (!TryGetSpawnAnySelection(out var selected)) ? "None" : selected.Label, () =>
			{
				StepSpawnAnyObject(1);
			});
			RectTransform row = Actions();
			ActionButton(row, "Previous object", () =>
			{
				StepSpawnAnyObject(-1);
			});
			Button button = ActionButton(row, "Spawn picked object", () =>
			{
				if (TryGetSpawnAnySelection(out var selected))
				{
					Submit(AdminCommand.SpawnObject, selected.Argument);
				}
			}, () => CanSpawn && TryGetSpawnAnySelection(out var _));
			TMP_Text caption = button.GetComponentInChildren<TMP_Text>();
			refreshBindings.Add(() =>
			{
				UiTitleCase.Apply(caption, TryGetSpawnAnySelection(out var selected) ? ("Spawn " + selected.Label) : "Spawn picked object");
			});
		}

		private bool HasSpawnAnyEntries(AdminSpawnCategory category)
		{
			if (spawnAnyCatalog == null)
			{
				return false;
			}
			foreach (AdminSpawnEntry item in spawnAnyCatalog)
			{
				if (item.Category == category)
				{
					return true;
				}
			}
			return false;
		}

		private bool TryGetSpawnAnySelection(out AdminSpawnEntry selected)
		{
			selected = default;
			if (spawnAnyCatalog == null)
			{
				return false;
			}
			int num = -1;
			for (int i = 0; i < spawnAnyCatalog.Count; i++)
			{
				if (spawnAnyCatalog[i].Category == spawnAnyCategory)
				{
					if (num < 0)
					{
						num = i;
					}
					if (spawnAnyCatalog[i].Argument == spawnAnyArgument)
					{
						selected = spawnAnyCatalog[i];
						return true;
					}
				}
			}
			if (num < 0)
			{
				return false;
			}
			selected = spawnAnyCatalog[num];
			spawnAnyArgument = selected.Argument;
			return true;
		}

		private void StepSpawnAnyCategory()
		{
			AdminSpawnCategory[] array = (AdminSpawnCategory[])Enum.GetValues(typeof(AdminSpawnCategory));
			int num = Array.IndexOf(array, spawnAnyCategory);
			for (int i = 1; i <= array.Length; i++)
			{
				AdminSpawnCategory category = array[(num + i) % array.Length];
				if (HasSpawnAnyEntries(category))
				{
					spawnAnyCategory = category;
					spawnAnyArgument = -1;
					break;
				}
			}
		}

		private void StepSpawnAnyObject(int direction)
		{
			if (spawnAnyCatalog == null || !TryGetSpawnAnySelection(out var selected))
			{
				return;
			}
			List<int> list = new List<int>();
			foreach (AdminSpawnEntry item in spawnAnyCatalog)
			{
				if (item.Category == spawnAnyCategory)
				{
					list.Add(item.Argument);
				}
			}
			int num = list.IndexOf(selected.Argument);
			spawnAnyArgument = list[(num + direction % list.Count + list.Count) % list.Count];
		}

		public void Toggle()
		{
			if (!DeveloperAccessPolicy.AreDeveloperSettingsAvailable || ModalCanvasIsolation.IsActive)
			{
				return;
			}
			if (open)
			{
				Close();
				return;
			}
			EnsureView();
			open = (IsLocalOpen = true);
			panelRoot.SetActive(value: true);
			if (underlyingCanvas != null && !underlyingCanvasHidden)
			{
				underlyingCanvasWasEnabled = underlyingCanvas.enabled;
				underlyingCanvas.enabled = false;
				underlyingCanvasHidden = true;
			}
			Canvas.ForceUpdateCanvases();
			CanvasDesignFrame[] componentsInChildren = panelRoot.GetComponentsInChildren<CanvasDesignFrame>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].RefreshLayout();
			}
			Refresh();
		}

		public void Close()
		{
			open = (IsLocalOpen = false);
			if (underlyingCanvasHidden)
			{
				if (underlyingCanvas != null)
				{
					underlyingCanvas.enabled = underlyingCanvasWasEnabled;
				}
				underlyingCanvasHidden = false;
			}
			if (EventSystem.current != null && panelRoot != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(panelRoot.transform))
			{
				EventSystem.current.SetSelectedGameObject(null);
			}
			if (panelRoot != null)
			{
				panelRoot.SetActive(value: false);
			}
		}

		private void OnDisable()
		{
			Close();
		}

		private void OnDestroy()
		{
			if (automationDebugMaterial != null)
			{
				UnityEngine.Object.Destroy(automationDebugMaterial);
			}
			if (commandHub != null)
			{
				commandHub.AdminCommandCompleted -= HandleAdminResult;
			}
			if (settingsFontMaterialReference != null)
			{
				TMP_MaterialManager.RemoveFallbackMaterialReference(settingsFontMaterialReference);
			}
		}

		private void Update()
		{
			UpdateAutomationDiagnostics();
			if (open)
			{
				if (!DeveloperAccessPolicy.AreDeveloperSettingsAvailable)
				{
					Close();
				}
				else if (Time.unscaledTime >= nextRefresh)
				{
					Refresh();
				}
			}
		}

		private void Refresh()
		{
			nextRefresh = Time.unscaledTime + 0.25f;
			if (peerLabel != null)
			{
				peerLabel.text = (IsServer ? "HOST  /  Crew actions affect everyone." : (Online ? "ADMIN  /  Crew actions are checked by the host." : "LOCAL PREVIEW  /  Start a run to use crew controls."));
			}
			foreach (Action refreshBinding in refreshBindings)
			{
				refreshBinding();
			}
		}

		private void EnsureView()
		{
			if (panelRoot != null)
			{
				return;
			}
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			font = ((productionCanvasView != null) ? productionCanvasView.MainMenuFont : TMP_Settings.defaultFontAsset);
			panelRoot = new GameObject("Admin Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			panelRoot.transform.SetParent(base.transform, worldPositionStays: false);
			Canvas component = panelRoot.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.overrideSorting = true;
			component.sortingOrder = 31000;
			CanvasScaler component2 = panelRoot.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1600f, 900f);
			component2.matchWidthOrHeight = 0.5f;
			if (TryBuildSettingsSkin(productionCanvasView))
			{
				return;
			}
			Rect(panelRoot.transform, "Dim", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
			RectTransform rectTransform = Rect(panelRoot.transform, "Admin Panel", new Vector2(0.055f, 0.065f), new Vector2(0.945f, 0.935f));
			rectTransform.gameObject.AddComponent<Image>().color = new Color(0.012f, 0.016f, 0.024f, 0.94f);
			Outline(rectTransform.gameObject, new Color(1f, 1f, 1f, 0.5f));
			LabelAt(rectTransform, "Title", "DEV / ADMIN", 42f, new Vector2(0.035f, 0.87f), new Vector2(0.72f, 0.98f));
			LabelAt(rectTransform, "Subtitle", "A few unfair advantages.", 20f, new Vector2(0.036f, 0.825f), new Vector2(0.7f, 0.885f)).color = Muted;
			RectTransform rect = Rect(rectTransform, "Close", new Vector2(0.84f, 0.885f), new Vector2(0.97f, 0.965f));
			MakeButton(rect, "CLOSE", Close);
			RectTransform rectTransform2 = Rect(rectTransform, "Categories", new Vector2(0.035f, 0.15f), new Vector2(0.215f, 0.79f));
			VerticalLayoutGroup verticalLayoutGroup = rectTransform2.gameObject.AddComponent<VerticalLayoutGroup>();
			verticalLayoutGroup.spacing = 12f;
			verticalLayoutGroup.childControlHeight = true;
			verticalLayoutGroup.childControlWidth = true;
			verticalLayoutGroup.childForceExpandHeight = false;
			foreach (Page value in Enum.GetValues(typeof(Page)))
			{
				Page selected = value;
				RectTransform rectTransform3 = Rect(rectTransform2, value.ToString(), Vector2.zero, Vector2.one);
				rectTransform3.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
				tabs.Add(MakeButton(rectTransform3, value.ToString(), () =>
				{
					SelectPage(selected);
				}));
			}
			RectTransform rectTransform4 = Rect(rectTransform, "Scroll", new Vector2(0.25f, 0.14f), new Vector2(0.965f, 0.8f));
			scroll = rectTransform4.gameObject.AddComponent<ScrollRect>();
			scroll.horizontal = false;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 35f;
			RectTransform rectTransform5 = Rect(rectTransform4, "Viewport", Vector2.zero, Vector2.one);
			rectTransform5.offsetMax = new Vector2(-18f, 0f);
			rectTransform5.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.08f);
			rectTransform5.gameObject.AddComponent<RectMask2D>();
			content = Rect(rectTransform5, "Content", new Vector2(0f, 1f), Vector2.one);
			content.pivot = new Vector2(0.5f, 1f);
			VerticalLayoutGroup verticalLayoutGroup2 = content.gameObject.AddComponent<VerticalLayoutGroup>();
			verticalLayoutGroup2.spacing = 12f;
			verticalLayoutGroup2.padding = new RectOffset(2, 2, 2, 8);
			verticalLayoutGroup2.childControlHeight = true;
			verticalLayoutGroup2.childForceExpandHeight = false;
			verticalLayoutGroup2.childControlWidth = true;
			content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			scroll.viewport = rectTransform5;
			scroll.content = content;
			RectTransform rectTransform6 = Rect(rectTransform4, "Scrollbar", new Vector2(1f, 0f), Vector2.one);
			rectTransform6.offsetMin = new Vector2(-8f, 0f);
			rectTransform6.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.1f);
			Scrollbar scrollbar = rectTransform6.gameObject.AddComponent<Scrollbar>();
			RectTransform rectTransform7 = Rect(rectTransform6, "Handle", Vector2.zero, Vector2.one);
			Image image = rectTransform7.gameObject.AddComponent<Image>();
			image.color = Muted;
			scrollbar.handleRect = rectTransform7;
			scrollbar.targetGraphic = image;
			scrollbar.direction = Scrollbar.Direction.BottomToTop;
			scroll.verticalScrollbar = scrollbar;
			peerLabel = LabelAt(rectTransform, "Peer status", "", 18f, new Vector2(0.035f, 0.035f), new Vector2(0.79f, 0.1f));
			peerLabel.color = Muted;
			LabelAt(rectTransform, "Shortcut", "F10 / ESC to close", 18f, new Vector2(0.8f, 0.035f), new Vector2(0.98f, 0.1f));
			SelectPage(page);
		}

		private bool TryBuildSettingsSkin(ProductionCanvasView menu)
		{
			if (menu == null || menu.SettingsScreenTemplate == null || menu.SettingsButtonTemplate("settings_apply") == null)
			{
				return false;
			}
			settingsStyle = menu;
			underlyingCanvas = menu.Canvas;
			ProductionCanvasView.SettingsRow settingsRow = menu.SettingsRowTemplate("gfx_shadows");
			settingsLabelMaterial = ((settingsRow?.label != null) ? settingsRow.label.fontSharedMaterial : null);
			if (settingsLabelMaterial != null && font != null && settingsLabelMaterial.mainTexture != font.atlasTexture)
			{
				if (settingsFontMaterialReference != null)
				{
					TMP_MaterialManager.RemoveFallbackMaterialReference(settingsFontMaterialReference);
				}
				settingsFontMaterialReference = TMP_MaterialManager.GetFallbackMaterial(settingsLabelMaterial, font.material);
				TMP_MaterialManager.AddFallbackMaterialReference(settingsFontMaterialReference);
				settingsLabelMaterial = settingsFontMaterialReference;
			}
			CanvasScaler canvasScaler = ((menu.Canvas != null) ? menu.Canvas.GetComponent<CanvasScaler>() : null);
			CanvasScaler component = panelRoot.GetComponent<CanvasScaler>();
			if (canvasScaler != null)
			{
				component.referenceResolution = canvasScaler.referenceResolution;
				component.matchWidthOrHeight = canvasScaler.matchWidthOrHeight;
				component.screenMatchMode = canvasScaler.screenMatchMode;
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(menu.SettingsScreenTemplate.gameObject, panelRoot.transform, worldPositionStays: false);
			gameObject.name = "Admin Settings Screen";
			ProductionCanvasView.ClearClonedControlEvents(gameObject);
			CanvasGroup component2 = gameObject.GetComponent<CanvasGroup>();
			component2.alpha = 1f;
			component2.interactable = true;
			component2.blocksRaycasts = true;
			scroll = gameObject.GetComponentInChildren<ScrollRect>(includeInactive: true);
			if (scroll == null)
			{
				throw new InvalidOperationException("Settings screen has no scroll panel.");
			}
			content = scroll.content;
			scroll.onValueChanged.AddListener((Vector2 _) =>
			{
				ProductionCanvasView.RefreshScrollableText(scroll);
			});
			Transform transform = gameObject.transform.Find("Design Frame");
			UiTitleCase.Apply(transform.Find("Settings Title").GetComponent<TMP_Text>(), "Admin");
			Button[] componentsInChildren = gameObject.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button in componentsInChildren)
			{
				if (!button.transform.IsChildOf(content))
				{
					if (button.name == "settings_apply")
					{
						button.name = ((button.name == "settings_apply") ? "Close" : "Back");
						UiTitleCase.Apply(button.GetComponentInChildren<TMP_Text>(includeInactive: true), (button.name == "Close") ? "Close" : "Back");
						button.interactable = true;
						button.gameObject.SetActive(value: true);
						button.onClick.AddListener(Close);
					}
					else
					{
						button.gameObject.SetActive(value: false);
					}
				}
			}
			Button original = menu.SettingsButtonTemplate("settings_graphics");
			RectTransform rectTransform = (RectTransform)scroll.transform;
			float num2 = rectTransform.sizeDelta.x / 5f;
			foreach (Page value in Enum.GetValues(typeof(Page)))
			{
				Page selected = value;
				Button button2 = UnityEngine.Object.Instantiate(original, transform, worldPositionStays: false);
				button2.name = value.ToString();
				ProductionCanvasView.ClearClonedControlEvents(button2.gameObject);
				RectTransform rectTransform2 = (RectTransform)button2.transform;
				rectTransform2.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x - rectTransform.sizeDelta.x * 0.5f + ((float)value + 0.5f) * num2, rectTransform2.anchoredPosition.y);
				rectTransform2.sizeDelta = new Vector2(num2 - 10f, rectTransform2.sizeDelta.y);
				UiTitleCase.Apply(button2.GetComponentInChildren<TMP_Text>(includeInactive: true), value.ToString());
				button2.interactable = true;
				button2.gameObject.SetActive(value: true);
				button2.onClick.AddListener(() =>
				{
					SelectPage(selected);
				});
				tabs.Add(button2);
			}
			peerLabel = gameObject.GetComponentsInChildren<TMP_Text>(includeInactive: true).FirstOrDefault((TMP_Text t) => t.name == "settings_status");
			gameObject.SetActive(value: true);
			SelectPage(page);
			return true;
		}

		private void StyleChoice(Button button, bool selected)
		{
			if (settingsStyle != null)
			{
				ProductionCanvasView.StyleSettingsChoice(button, selected);
			}
			else
			{
				button.image.color = (selected ? Accent : Fill);
			}
		}

		private void SelectPage(Page selected)
		{
			page = selected;
			status = string.Empty;
			pressedRow = (statusRow = null);
			refreshBindings.Clear();
			for (int num = content.childCount - 1; num >= 0; num--)
			{
				GameObject gameObject = content.GetChild(num).gameObject;
				gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(gameObject);
				}
			}
			for (int i = 0; i < tabs.Count; i++)
			{
				StyleChoice(tabs[i], i == (int)page);
			}
			switch (page)
			{
			case Page.Crew:
				BuildCrew();
				break;
			case Page.Weather:
				BuildWeather();
				break;
			case Page.Spawning:
				BuildSpawning();
				break;
			case Page.Debug:
				BuildDebug();
				break;
			case Page.Recording:
				BuildRecording();
				break;
			}
			TMP_Text feedback = Section("", "");
			feedbackRow = feedback.transform.parent;
			string shownStatus = null;
			Transform shownRow = null;
			refreshBindings.Add(() =>
			{
				feedback.text = status;
				bool flag = !string.IsNullOrWhiteSpace(status);
				feedbackRow.gameObject.SetActive(flag);
				if (flag && (!(status == shownStatus) || !(statusRow == shownRow)))
				{
					shownStatus = status;
					shownRow = statusRow;
					ShowStatusByRow();
				}
			});
			Canvas.ForceUpdateCanvases();
			scroll.StopMovement();
			scroll.verticalNormalizedPosition = 1f;
			Refresh();
		}

		private void BuildCrew()
		{
			Section("Your player", "These controls affect only your player.");
			AddSpawnAsPlayerButton();
			CycleRow("Visibility", VisibilityLabel, CycleVisibility, () => CanCommand && LocalPlayer != null);
			ToggleRow("Fly", () => LocalPlayer != null && LocalPlayer.IsAdminFlying, (bool value) =>
			{
				Submit(AdminCommand.SetFlight, value ? 1 : 0);
			}, () => CanCommand && LocalPlayer != null && (LocalPlayer.IsAdminFlying || LocalPlayer.CanEnableAdminFlight));
			ToggleRow("Ghost mode", () => LocalPlayer != null && LocalPlayer.IsAdminGhost, (bool value) =>
			{
				Submit(AdminCommand.SetGhost, value ? 1 : 0);
			}, () => CanCommand && LocalPlayer != null && (LocalPlayer.IsAdminGhost || LocalPlayer.CanEnableAdminGhost));
			Section("Flight controls", "Move and look normally. Hold Jump to rise, Crouch to descend, and Sprint to move faster. Ghost mode needs Fly: you pass through everything, and it ends when you stop flying.", 140f);
			TMP_Text cash = Section("CREW CASH", "");
			refreshBindings.Add(() =>
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				CampaignVanHub active = CampaignVanHub.Active;
				cash.text = $"Shared balance: ${EconomyDisplay.Money((activeLocalDirector != null) ? activeLocalDirector.CrewCash : ((active != null) ? active.CrewBank : 0))}";
			});
			RectTransform rectTransform = Actions();
			TMP_InputField tMP_InputField = Input(rectTransform, "Cash amount", crewFundsInput);
			tMP_InputField.onValueChanged.AddListener((string value) =>
			{
				crewFundsInput = value;
			});
			Gate(tMP_InputField, () => CanCommand);
			ActionButton(rectTransform, "Give crew cash", GiveCash, () => CanCommand);
			Section("SHOP", "Unlocks every shop item and upgrade for this session. Bars the run from the leaderboards.");
			ToggleRow("Unlock all shop items", () => HaystackDirector.ActiveLocalDirector?.DevUnlockAll ?? false, (bool value) =>
			{
				Submit(AdminCommand.UnlockAll, value ? 1 : 0);
			}, () => CanCommand && HaystackDirector.ActiveLocalDirector != null);
			Section("CREW HEALTH", "Heal and revive everyone in the current run.");
			ActionButton(Actions(), "Heal everyone", () =>
			{
				Submit(AdminCommand.HealCrew);
			}, () => CanCommand);
			Section("TUTORIAL", "Replays the first-time tutorial for you: a fresh guide paper and the shop walkthrough.");
			ActionButton(Actions(), "Restart tutorial", () =>
			{
				FirstTimeShopTutorial.Restart();
				Submit(AdminCommand.RestartTutorial);
			}, () => CanCommand && LocalPlayer != null && HaystackDirector.ActiveLocalDirector != null);
			Section("MACHINE MODELS", "Compare the remade machine models (default) with the old ones. Gameplay is unchanged.");
			rectTransform = Actions();
			ActionButton(rectTransform, "Show new models", () =>
			{
				MachineRemakes.Enabled = true;
			}, () => !MachineRemakes.Enabled);
			ActionButton(rectTransform, "Show old models", () =>
			{
				MachineRemakes.Enabled = false;
			}, () => MachineRemakes.Enabled);
			Section("NEW LEVEL", "Resets the current level with a fresh seed and regroups the crew.");
			rectTransform = Actions();
			ActionButton(rectTransform, "Reset level (new seed)", () =>
			{
				Submit(AdminCommand.ResetLevel);
			}, () => CanCommand);
			ActionButton(rectTransform, "Switch biome", () =>
			{
				Submit(AdminCommand.SwitchBiome);
			}, () => CanCommand);
		}

		private void GiveCash()
		{
			if (!long.TryParse((crewFundsInput ?? string.Empty).Replace("$", string.Empty).Replace(",", string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result <= 0)
			{
				status = "Enter a whole-dollar amount greater than zero.";
				return;
			}
			int argument = (int)Math.Min(2147483647L, result);
			Submit(AdminCommand.GiveCash, argument);
		}

		private void Submit(AdminCommand command, int argument = 0, float value = 0f, float secondary = 0f)
		{
			CampaignVanHub active = CampaignVanHub.Active;
			if (active != commandHub)
			{
				if (commandHub != null)
				{
					commandHub.AdminCommandCompleted -= HandleAdminResult;
				}
				commandHub = active;
				if (commandHub != null)
				{
					commandHub.AdminCommandCompleted += HandleAdminResult;
				}
			}
			status = "Waiting for host...";
			statusRow = pressedRow;
			if (active == null || !active.RequestAdminCommand(command, argument, value, secondary))
			{
				status = "Start a run to use admin controls.";
			}
		}

		private void Pressed(Transform row, Action action)
		{
			pressedRow = row;
			string text = status;
			action();
			if (status != text)
			{
				statusRow = row;
			}
			Refresh();
		}

		private void ShowStatusByRow()
		{
			if (!(feedbackRow == null) && !(statusRow == null) && !(statusRow.parent != content) && !(scroll == null))
			{
				feedbackRow.SetAsLastSibling();
				feedbackRow.SetSiblingIndex(statusRow.GetSiblingIndex() + 1);
				Canvas.ForceUpdateCanvases();
				Vector3[] array = new Vector3[4];
				((RectTransform)feedbackRow).GetWorldCorners(array);
				float y = array[0].y;
				float y2 = array[1].y;
				scroll.viewport.GetWorldCorners(array);
				float num = array[0].y - y;
				float num2 = y2 - array[1].y;
				if (!(num <= 0f) || !(num2 <= 0f))
				{
					scroll.StopMovement();
					content.position += new Vector3(0f, (num > 0f) ? num : (0f - num2), 0f);
				}
			}
		}

		private void HandleAdminResult(string feedback)
		{
			status = feedback;
			nextRefresh = 0f;
		}

		private void BuildWeather()
		{
			Section("WEATHER HAZARDS", "Controls affect the whole crew. Use AUTO to restore the storm schedule.");
			TMP_Text current = Section("CURRENT CONDITIONS", "");
			refreshBindings.Add(() =>
			{
				WeatherHazardDirector active2 = WeatherHazardDirector.Active;
				current.text = ((active2 == null) ? "Available after an outdoor job loads." : string.Format("{0}   |   Wind {1:0.00}   |   Rain {2}", WeatherPhase(active2), active2.CurrentWindStrength, active2.IsRaining ? "ON" : "OFF"));
			});
			RectTransform row = Actions();
			WeatherButton(row, "WEATHER AUTO", WeatherHazardDirector.DebugWeatherScenario.Automatic);
			WeatherButton(row, "STOP ALL", WeatherHazardDirector.DebugWeatherScenario.Clear);
			row = Actions();
			WeatherButton(row, "WIND ONLY", WeatherHazardDirector.DebugWeatherScenario.WindOnly);
			WeatherButton(row, "RAIN ONLY", WeatherHazardDirector.DebugWeatherScenario.RainOnly);
			WeatherButton(Actions(), "COMBINED STORM", WeatherHazardDirector.DebugWeatherScenario.CombinedStorm);
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if (active != null && active.TargetWindPower > 0.05f)
			{
				windPowerSlider = active.TargetWindPower;
			}
			SliderRow("Forced wind power", 0.05f, 3f, () => windPowerSlider, (float value) =>
			{
				windPowerSlider = value;
				WeatherHazardDirector active2 = WeatherHazardDirector.Active;
				if (active2 != null && active2.WindDebugMode == WeatherHazardDirector.DebugWindMode.ForcedOn)
				{
					if (Online)
					{
						Submit(AdminCommand.WindPower, 0, windPowerSlider);
					}
					else
					{
						active2.SetWindDebugOverrideServer(WeatherHazardDirector.DebugWindMode.ForcedOn, windPowerSlider);
					}
				}
			}, () => CanTune && WeatherHazardDirector.Active != null);
			if (NeedleGameMode.ProjectEnabled)
			{
				Section("NEEDLE RUN", "Daylight is fixed. The run timer continues normally.");
				return;
			}
			SliderRow("Clock speed", 0.25f, 8f, () => RunClock.DebugSpeedMultiplier, (float value) =>
			{
				TuneClock(value, ProceduralCampaignLevel.NightDebugOverride);
			}, CanTuneClock);
			SliderRow("Time of day (-0.05 = automatic)", -0.05f, 1f, () => ProceduralCampaignLevel.NightDebugOverride, (float value) =>
			{
				TuneClock(RunClock.DebugSpeedMultiplier, (value < 0f) ? (-1f) : value);
			}, CanTuneClock);
		}

		private bool CanTuneClock()
		{
			if (sharedClock == null)
			{
				sharedClock = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			}
			if (Online)
			{
				return CanCommand;
			}
			return true;
		}

		private void TuneClock(float speed, float nightOverride)
		{
			if (CanTuneClock())
			{
				if (Online)
				{
					Submit(AdminCommand.Clock, 0, speed, nightOverride);
					return;
				}
				RunClock.DebugSpeedMultiplier = speed;
				ProceduralCampaignLevel.NightDebugOverride = nightOverride;
			}
		}

		private static string WeatherPhase(WeatherHazardDirector weather)
		{
			if (!weather.CombinedStormActive)
			{
				if (!weather.CombinedStormWarningActive)
				{
					if (!weather.IsRaining)
					{
						if (!(weather.CurrentWindStrength > 0.05f))
						{
							return "CALM";
						}
						return "WIND";
					}
					return "RAIN";
				}
				return $"APPROACH ({weather.WindWarningSecondsRemaining:0}s)";
			}
			return "STORM";
		}

		private void WeatherButton(RectTransform row, string label, WeatherHazardDirector.DebugWeatherScenario scenario)
		{
			ActionButton(row, label, () =>
			{
				if (Online)
				{
					Submit(AdminCommand.Weather, (int)scenario, windPowerSlider);
				}
				else
				{
					WeatherHazardDirector.Active?.SetDebugWeatherScenarioServer(scenario, windPowerSlider);
				}
			}, () => CanTune && WeatherHazardDirector.Active != null);
		}

		private void BuildSpawning()
		{
			ActionButton(Actions(), "Spawn needle", () =>
			{
				Submit(AdminCommand.SpawnNeedle);
			}, () => CanCommand && HaystackDirector.ActiveLocalDirector != null);
			BuildSpawnAnyObject();
			BuildNeedleCollectionAdmin();
			if (CranePolicy.Enabled)
			{
				BuildCraneAdmin();
			}
			Section("SPAWN PRIZE PLUSHIE", "Creates a collectible claw prize in front of you.");
			RectTransform row = null;
			foreach (ClawPrizeRarity value6 in Enum.GetValues(typeof(ClawPrizeRarity)))
			{
				if ((int)value6 % 2 == 0)
				{
					row = Actions();
				}
				ClawPrizeRarity value = value6;
				ActionButton(row, $"{value} plushie", () =>
				{
					Submit(AdminCommand.SpawnClawPrize, (int)value);
				}, () => CanSpawn);
			}
			foreach (ClawPrizeRarity value7 in Enum.GetValues(typeof(ClawPrizeRarity)))
			{
				if ((int)value7 % 2 == 0)
				{
					row = Actions();
				}
				ClawPrizeRarity value2 = value7;
				ActionButton(row, $"{value2} cash plushie", () =>
				{
					Submit(AdminCommand.SpawnClawPrize, (int)(4 + value2));
				}, () => CanSpawn);
			}
			Section("SPAWN TEST HAY", "Creates a normal loose piece in front of you.");
			row = Actions();
			HayRarity[] array = new HayRarity[4]
			{
				HayRarity.Common,
				HayRarity.Gold,
				HayRarity.Lapis,
				HayRarity.Diamond
			};
			foreach (HayRarity hayRarity in array)
			{
				HayRarity value3 = hayRarity;
				ActionButton(row, value3.ToString(), () =>
				{
					Submit(AdminCommand.SpawnHay, (int)value3);
				}, () => CanSpawn);
			}
			Section("SPAWN BURIED OBJECT", "Spawns in front of you. Test discoveries are not added to the save.");
			int num2 = 0;
			foreach (BuriedFindType value8 in Enum.GetValues(typeof(BuriedFindType)))
			{
				if (FullGameToolPolicy.Allows(BuriedFindInventory.ToTool(value8)))
				{
					if (num2++ % 2 == 0)
					{
						row = Actions();
					}
					BuriedFindType value4 = value8;
					Button choice = ActionButton(row, FormatBuriedFindName(value4), () =>
					{
						selectedBuriedFindType = value4;
					});
					refreshBindings.Add(() =>
					{
						StyleChoice(choice, selectedBuriedFindType == value4);
					});
				}
			}
			Button button = ActionButton(Actions(), "Spawn selected object", () =>
			{
				Submit(AdminCommand.SpawnBuriedFind, (int)selectedBuriedFindType);
			}, () => CanSpawn);
			TMP_Text caption = button.GetComponentInChildren<TMP_Text>();
			refreshBindings.Add(() =>
			{
				UiTitleCase.Apply(caption, "Spawn " + FormatBuriedFindName(selectedBuriedFindType));
			});
			Section("EXPLOSION SIZE", "Changes damage, hay removal, chain range and VFX for the next blast.");
			SliderRow("Blast radius", 0.25f, 10f, () => ExplosiveFindItemBase.AdminExplosionSizeMultiplier, TuneExplosionSize, () => CanTune);
			row = Actions();
			float[] array2 = new float[4] { 1f, 2f, 5f, 10f };
			foreach (float num3 in array2)
			{
				float value5 = num3;
				ActionButton(row, $"{value5:0}x", () =>
				{
					TuneExplosionSize(value5);
				}, () => CanTune);
			}
		}

		private void TuneExplosionSize(float value)
		{
			if (Online)
			{
				Submit(AdminCommand.ExplosionSize, 0, value);
			}
			else
			{
				ExplosiveFindItemBase.AdminExplosionSizeMultiplier = value;
			}
		}

		internal static string DescribeHaystackFinds(HaystackDirector director)
		{
			if (director == null || !director.IsSpawned)
			{
				return "No haystack is loaded.";
			}
			SortedDictionary<string, int> sortedDictionary = new SortedDictionary<string, int>(StringComparer.Ordinal);
			SortedDictionary<string, int> sortedDictionary2 = new SortedDictionary<string, int>(StringComparer.Ordinal);
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (!director.TryGetBuriedFindSnapshot(i, out var snapshot) || snapshot.findId == 0 || !BuriedFindTypes.IsKnown(snapshot.type))
				{
					continue;
				}
				BuriedFindType buriedFindType = (BuriedFindType)snapshot.type;
				if (buriedFindType != BuriedFindType.Rock && buriedFindType != BuriedFindType.Carrot && snapshot.logicalStrandIndex >= 0)
				{
					string key = FormatBuriedFindName(buriedFindType);
					sortedDictionary.TryAdd(key, 0);
					sortedDictionary2.TryAdd(key, 0);
					num++;
					if (snapshot.lifecycle == 0)
					{
						sortedDictionary[key]++;
						num2++;
					}
					else
					{
						sortedDictionary2[key]++;
					}
				}
			}
			StringBuilder stringBuilder = new StringBuilder();
			int needleSpawnThresholdPermille = director.NeedleSpawnThresholdPermille;
			stringBuilder.AppendLine(director.IsFreePlay ? "Needle: Free Play collection needles" : ((!director.NeedlePlaced) ? $"Needle: not spawned yet, appears at {(float)needleSpawnThresholdPermille / 10f:0.#}% hay removed (now {(float)director.RemovedHayPermille / 10f:0.#}%)" : ((needleSpawnThresholdPermille > 0) ? $"Needle: spawned (rule: at {(float)needleSpawnThresholdPermille / 10f:0.#}% hay removed)" : "Needle: placed at the start of the run")));
			stringBuilder.AppendLine($"{num} finds spawned in the pile: {num2} still buried, {num - num2} found");
			foreach (KeyValuePair<string, int> item in sortedDictionary)
			{
				stringBuilder.AppendLine($"{item.Key} x{item.Value + sortedDictionary2[item.Key]}   (buried {item.Value}, found {sortedDictionary2[item.Key]})");
			}
			return stringBuilder.ToString().TrimEnd();
		}

		private static string FormatBuriedFindName(BuriedFindType type)
		{
			return type switch
			{
				BuriedFindType.BeeNest => "Bee Nest", 
				BuriedFindType.WrappedPackage => "Wrapped Package", 
				BuriedFindType.GardenGnome => "Martin", 
				BuriedFindType.BowlingBall => "Bowling Ball", 
				BuriedFindType.AirstrikeRemote => "Airstrike Remote", 
				BuriedFindType.UnlabeledPills => "Unlabeled Pills", 
				BuriedFindType.JokerNeedle => "Joker Needle", 
				BuriedFindType.SoulOrb => "Soul Orb", 
				_ => type.ToString(), 
			};
		}

		private void BuildDebug()
		{
			BuildAutomationDiagnostics();
			TMP_Text runTime = Section(GameLocalization.Text("Time"), "");
			refreshBindings.Add(() =>
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (sharedClock == null)
				{
					sharedClock = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
				}
				double val = ((activeLocalDirector != null && activeLocalDirector.IsSpawned) ? ((double)activeLocalDirector.ElapsedSeconds) : ((sharedClock != null) ? sharedClock.ElapsedSeconds : 0.0));
				TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, val));
				runTime.text = $"{(long)timeSpan.TotalHours:00}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}";
			});
			Section("HAY DEBUG", "Local overlays. These do not change what other players see.");
			ToggleRow("Excavation collision wireframes", () => ShowHayCollisionDebug, (bool value) =>
			{
				ShowHayCollisionDebug = value;
			});
			ToggleRow("Local hay interaction ray", () => ShowHayInteractionDebug, (bool value) =>
			{
				ShowHayInteractionDebug = value;
			});
			ToggleRow("Needle X-ray trace", () => ShowNeedleXrayDebug, (bool value) =>
			{
				ShowNeedleXrayDebug = value;
			});
			ToggleRow("Every buried-object X-ray trace", () => ShowBuriedFindXrayDebug, (bool value) =>
			{
				ShowBuriedFindXrayDebug = value;
			});
			ToggleRow("Metal detector and magnet ranges", () => ShowToolRangeDebug, (bool value) =>
			{
				ShowToolRangeDebug = value;
			});
			ToggleRow("Hide hay dome visuals (local X-ray view)", () => HideHayDomeVisuals, (bool value) =>
			{
				HideHayDomeVisuals = value;
			});
			ToggleRow("List buried finds in the haystack", () => ShowBuriedFindList, (bool value) =>
			{
				ShowBuriedFindList = value;
			});
			TMP_Text finds = Section("BURIED FINDS IN THE HAYSTACK", "", 530f);
			refreshBindings.Add(() =>
			{
				finds.text = (ShowBuriedFindList ? DescribeHaystackFinds(HaystackDirector.ActiveLocalDirector) : "Turn on \"List buried finds in the haystack\" to see every find this run spawned in the pile.");
			});
			TMP_Text collision = Section("COLLISION", "", 110f);
			refreshBindings.Add(() =>
			{
				HayExcavationCollider hayExcavationCollider = UnityEngine.Object.FindFirstObjectByType<HayExcavationCollider>();
				collision.text = ((hayExcavationCollider == null) ? "Hay collision is not loaded." : ($"Chunks {hayExcavationCollider.ChunkCount:N0}   Dirty {hayExcavationCollider.DirtyChunkCount:N0}   Rebuilds {hayExcavationCollider.RuntimeChunkRebuildCount:N0}\n" + $"Last {hayExcavationCollider.LastRuntimeChunkRebuildMilliseconds:0.00} ms   Max {hayExcavationCollider.MaximumRuntimeChunkRebuildMilliseconds:0.00} ms"));
			});
			TMP_Text diagnostics = Section("POLISH / PRESENTATION DEBUG", "", 190f);
			refreshBindings.Add(() =>
			{
				GameplayVfxStats stats = GameplayVfxRouter.Stats;
				diagnostics.text = (GameplayEventSfx.HasRecordedEvent ? $"SFX last: {GameplayEventSfx.LastEvent}" : "SFX last: none") + $"   |   Mix: {GameplayEventSfx.CurrentSnapshot}\n" + $"VFX pool: {stats.Active:N0}/{stats.Capacity:N0} active   {stats.Played:N0} played\n" + $"Particles: {GameplayVfxRouter.Quality}   Cap {24}   Reduced {GameplayVfxRouter.ReducedParticles}\n" + $"Drops: distance {stats.DroppedByDistance}, global {stats.DroppedByGlobalCap}, effect {stats.DroppedByEffectCap}, " + $"quality {stats.DroppedByQuality}, rate {stats.DroppedByRateLimit}";
			});
		}

		private void BuildRecording()
		{
			Section("CAMERA & HUD", "Local recording controls.");
			SliderRow(GameLocalization.Text("Spectator camera speed"), 0.5f, 40f, () => FilmCameraController.FlySpeed, (float value) =>
			{
				FilmCameraController.FlySpeed = value;
			}, () => DeveloperAccessPolicy.AreDeveloperSettingsAvailable);
			ToggleRow("Film camera preview while playing (PiP)", () => FilmCameraController.BackgroundPreviewEnabled, (bool value) =>
			{
				FilmCameraController.BackgroundPreviewEnabled = value;
			});
			ToggleRow("Hide HUD for recording (timer, cash, hotbar)", () => HideGameplayHud, (bool value) =>
			{
				HideGameplayHud = value;
			});
			Section("INVISIBLE SPECTATOR", "Spectating is restricted to authorized developer accounts.");
			AddSpawnAsPlayerButton();
			ToggleRow("Join lobbies as invisible spectator", () => DeveloperAccessPolicy.JoinAsSpectator, (bool value) =>
			{
				DeveloperAccessPolicy.JoinAsSpectator = value;
			});
			Button spectator = ActionButton(Actions(), "Enter invisible spectator mode now", () =>
			{
				PhysicsPlayerController localPlayer = LocalPlayer;
				if (localPlayer != null)
				{
					localPlayer.RequestDeveloperSpectator(!localPlayer.IsDeveloperSpectator);
				}
			}, () => LocalPlayer != null);
			refreshBindings.Add(() =>
			{
				spectator.GetComponentInChildren<TMP_Text>().text = ((LocalPlayer != null && LocalPlayer.IsDeveloperSpectator) ? "Exit invisible spectator mode" : "Enter invisible spectator mode now");
			});
			TMP_Text staging = Section("MARKETING STAGING", "");
			refreshBindings.Add(() =>
			{
				staging.text = MarketingStagingController.AvailabilityMessage;
			});
			Button stage = ActionButton(Actions(), "Enter camera + object / actor staging", () =>
			{
				Close();
				MarketingStagingController.ToggleOn(base.gameObject);
			}, () => MarketingStagingController.IsAvailableOnThisPeer);
			refreshBindings.Add(() =>
			{
				stage.GetComponentInChildren<TMP_Text>().text = (MarketingStagingController.IsActive ? "Exit marketing staging" : "Enter camera + object / actor staging");
			});
			BuildLocalAppearanceControls();
		}

		private void AddSpawnAsPlayerButton()
		{
			Button button = ActionButton(Actions(), "Spawn as player", () =>
			{
				Submit(AdminCommand.SpawnAsPlayer);
			}, () => CanCommand && LocalPlayer == null && (NetworkManager.Singleton.GetComponent<GameNetworkSession>()?.IsLocalSpectatorClient ?? false));
			refreshBindings.Add(() =>
			{
				button.gameObject.SetActive(LocalPlayer == null);
			});
		}

		private RectTransform Row(string name, float height)
		{
			RectTransform rectTransform = Rect(content, name, Vector2.zero, Vector2.one);
			rectTransform.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
			return rectTransform;
		}

		private TMP_Text Section(string title, string detail, float height = 88f)
		{
			RectTransform parent = Row((title.Length == 0) ? "Action status" : title, height);
			LabelAt(parent, "Heading", title, 25f, new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -34f), new Vector2(-8f, 0f));
			TMP_Text tMP_Text = LabelAt(parent, "Description", detail, 19f, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, -36f));
			tMP_Text.color = Muted;
			tMP_Text.alignment = TextAlignmentOptions.TopLeft;
			return tMP_Text;
		}

		private RectTransform Actions()
		{
			RectTransform rectTransform = Row("Actions", 58f);
			HorizontalLayoutGroup horizontalLayoutGroup = rectTransform.gameObject.AddComponent<HorizontalLayoutGroup>();
			horizontalLayoutGroup.spacing = 12f;
			horizontalLayoutGroup.padding = new RectOffset(2, 2, 2, 2);
			horizontalLayoutGroup.childControlWidth = true;
			horizontalLayoutGroup.childForceExpandWidth = true;
			horizontalLayoutGroup.childControlHeight = true;
			horizontalLayoutGroup.childForceExpandHeight = true;
			return rectTransform;
		}

		private Button ActionButton(RectTransform row, string label, Action action, Func<bool> allowed = null)
		{
			RectTransform rectTransform = Rect(row, label, Vector2.zero, Vector2.one);
			LayoutElement layoutElement = rectTransform.gameObject.AddComponent<LayoutElement>();
			layoutElement.flexibleWidth = 1f;
			layoutElement.minWidth = 0f;
			Button button = MakeButton(rectTransform, label, () =>
			{
				if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && (allowed == null || allowed()))
				{
					Pressed(row, action);
				}
			});
			if (allowed != null)
			{
				Gate(button, allowed);
			}
			return button;
		}

		private static string VisibilityLabel()
		{
			PhysicsPlayerController localPlayer = LocalPlayer;
			if (localPlayer == null || !localPlayer.IsAdminInvisible)
			{
				return "EVERYONE";
			}
			if (localPlayer.AdminVisibleTo == ulong.MaxValue)
			{
				return "NOBODY";
			}
			foreach (var (num, text) in OtherCrew())
			{
				if (num == localPlayer.AdminVisibleTo)
				{
					return "ONLY " + text;
				}
			}
			return "NOBODY";
		}

		private void CycleVisibility()
		{
			PhysicsPlayerController localPlayer = LocalPlayer;
			if (localPlayer == null)
			{
				return;
			}
			List<int> list = new List<int> { -2, -1 };
			foreach (var item3 in OtherCrew())
			{
				ulong item = item3.id;
				list.Add((int)item);
			}
			int item2 = ((!localPlayer.IsAdminInvisible) ? (-2) : ((localPlayer.AdminVisibleTo == ulong.MaxValue) ? (-1) : ((int)localPlayer.AdminVisibleTo)));
			int num = Mathf.Max(0, list.IndexOf(item2));
			Submit(AdminCommand.SetVisibleTo, list[(num + 1) % list.Count]);
		}

		private static List<(ulong id, string name)> OtherCrew()
		{
			List<(ulong, string)> list = new List<(ulong, string)>();
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (!(physicsPlayerController == null) && physicsPlayerController.IsSpawned && !physicsPlayerController.IsOwner && !physicsPlayerController.IsDeveloperSpectator)
				{
					NetworkPlayerNameTag component = physicsPlayerController.GetComponent<NetworkPlayerNameTag>();
					list.Add((physicsPlayerController.OwnerClientId, (component != null) ? component.DisplayName : ("Player " + physicsPlayerController.OwnerClientId)));
				}
			}
			list.Sort(((ulong, string) a, (ulong, string) b) => a.Item1.CompareTo(b.Item1));
			return list;
		}

		private void CycleRow(string label, Func<string> get, Action next, Func<bool> allowed = null)
		{
			if (settingsStyle != null)
			{
				ProductionCanvasView.SettingsRow styled = settingsStyle.CloneSettingsRow("gfx_shadows", content);
				styled.root.name = label;
				UiTitleCase.Apply(styled.label, label);
				styled.control.interactable = true;
				styled.control.onClick.AddListener(() =>
				{
					if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && !ModalCanvasIsolation.IsActive && (allowed == null || allowed()))
					{
						Pressed(styled.root.transform, next);
					}
				});
				if (allowed != null)
				{
					Gate(styled.control, allowed);
				}
				GameLocalization.KeepOriginal(styled.value);
				refreshBindings.Add(() =>
				{
					styled.value.text = get();
				});
			}
			else
			{
				RectTransform row = Actions();
				ActionButton(row, label, next, allowed);
				TMP_Text value = Section("", "");
				refreshBindings.Add(() =>
				{
					value.text = label + ": " + get();
				});
			}
		}

		private void Gate(Selectable selectable, Func<bool> allowed)
		{
			refreshBindings.Add(() =>
			{
				bool flag = allowed();
				selectable.interactable = flag;
				Fade(selectable, flag);
			});
		}

		private static void Fade(Selectable selectable, bool on)
		{
			GameObject gameObject = ((selectable.targetGraphic != null && selectable.targetGraphic.TryGetComponent<CanvasGroup>(out var _)) ? selectable.targetGraphic.gameObject : selectable.gameObject);
			if (!gameObject.TryGetComponent<CanvasGroup>(out var component2))
			{
				if (on)
				{
					return;
				}
				component2 = gameObject.AddComponent<CanvasGroup>();
			}
			float num = (on ? 1f : 0.45f);
			if (!Mathf.Approximately(component2.alpha, num))
			{
				component2.alpha = num;
			}
		}

		private void ToggleRow(string label, Func<bool> get, Action<bool> set, Func<bool> allowed = null)
		{
			if (settingsStyle != null)
			{
				ProductionCanvasView.SettingsRow styled = settingsStyle.CloneSettingsRow("gfx_shadows", content);
				styled.root.name = label;
				UiTitleCase.Apply(styled.label, label);
				styled.control.interactable = true;
				styled.control.onClick.AddListener(() =>
				{
					if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && !ModalCanvasIsolation.IsActive && (allowed == null || allowed()))
					{
						Pressed(styled.root.transform, () =>
						{
							set(!get());
						});
					}
				});
				if (allowed != null)
				{
					Gate(styled.control, allowed);
				}
				refreshBindings.Add(() =>
				{
					styled.value.text = (get() ? "ON" : "OFF");
				});
				return;
			}
			RectTransform row = Row(label, 66f);
			row.gameObject.AddComponent<Image>().color = Fill;
			LabelAt(row, "Label", label, 22f, new Vector2(0.02f, 0f), new Vector2(0.82f, 1f));
			RectTransform rect = Rect(row, "Toggle", new Vector2(0.84f, 0.15f), new Vector2(0.98f, 0.85f));
			Button button = MakeButton(rect, "", () =>
			{
				if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && !ModalCanvasIsolation.IsActive && (allowed == null || allowed()))
				{
					Pressed(row, () =>
					{
						set(!get());
					});
				}
			});
			if (allowed != null)
			{
				Gate(button, allowed);
			}
			TMP_Text value = button.GetComponentInChildren<TMP_Text>();
			refreshBindings.Add(() =>
			{
				bool flag = get();
				value.text = (flag ? "ON" : "OFF");
				button.image.color = (flag ? Accent : Fill);
			});
		}

		private void SliderRow(string label, float min, float max, Func<float> get, Action<float> set, Func<bool> allowed)
		{
			label = UiTitleCase.Format(label);
			ProductionCanvasView.SettingsRow styled;
			if (settingsStyle != null)
			{
				styled = settingsStyle.CloneSettingsRow("gfx_render_scale", content);
				styled.root.name = label;
				UiTitleCase.Apply(styled.label, label);
				styled.slider.minValue = min;
				styled.slider.maxValue = max;
				styled.slider.wholeNumbers = false;
				styled.slider.onValueChanged.AddListener(Apply);
				styled.input.onEndEdit.AddListener((string value) =>
				{
					if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && float.IsFinite(result))
					{
						Apply(result);
					}
					styled.input.SetTextWithoutNotify(get().ToString("0.00", CultureInfo.InvariantCulture));
				});
				Gate(styled.slider, allowed);
				Gate(styled.input, allowed);
				refreshBindings.Add(() =>
				{
					styled.slider.SetValueWithoutNotify(get());
					if (!styled.input.isFocused)
					{
						styled.input.SetTextWithoutNotify(get().ToString("0.00", CultureInfo.InvariantCulture));
					}
				});
				return;
			}
			RectTransform row = Row(label, 108f);
			row.gameObject.AddComponent<Image>().color = Fill;
			TMP_Text title = LabelAt(row, "Value", "", 22f, new Vector2(0.02f, 0.52f), new Vector2(0.98f, 1f));
			RectTransform rectTransform = Rect(row, "Slider", new Vector2(0.03f, 0.12f), new Vector2(0.97f, 0.5f));
			Slider slider = rectTransform.gameObject.AddComponent<Slider>();
			slider.minValue = min;
			slider.maxValue = max;
			Rect(rectTransform, "Track", new Vector2(0f, 0.4f), new Vector2(1f, 0.6f)).gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.22f);
			RectTransform rectTransform2 = Rect(rectTransform, "Handle area", Vector2.zero, Vector2.one);
			rectTransform2.offsetMin = new Vector2(10f, 0f);
			rectTransform2.offsetMax = new Vector2(-10f, 0f);
			RectTransform rectTransform3 = Rect(rectTransform2, "Handle", Vector2.zero, new Vector2(0f, 1f));
			rectTransform3.sizeDelta = new Vector2(20f, 0f);
			Image image = rectTransform3.gameObject.AddComponent<Image>();
			image.color = Color.white;
			slider.handleRect = rectTransform3;
			slider.targetGraphic = image;
			slider.onValueChanged.AddListener((float value) =>
			{
				if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && allowed())
				{
					pressedRow = row;
					set(value);
					title.text = $"{label}: {get():0.00}";
				}
			});
			Gate(slider, allowed);
			refreshBindings.Add(() =>
			{
				slider.SetValueWithoutNotify(get());
				title.text = $"{label}: {get():0.00}";
			});
			void Apply(float value)
			{
				if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable && allowed())
				{
					Pressed(styled.root.transform, () =>
					{
						set(Mathf.Clamp(value, min, max));
					});
				}
			}
		}

		private TMP_InputField Input(RectTransform parent, string name, string initial)
		{
			if (settingsStyle != null)
			{
				TMP_InputField tMP_InputField = UnityEngine.Object.Instantiate(settingsStyle.SettingsRowTemplate("gfx_render_scale").input, parent, worldPositionStays: false);
				tMP_InputField.name = name;
				ProductionCanvasView.ClearClonedControlEvents(tMP_InputField.gameObject);
				tMP_InputField.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
				tMP_InputField.contentType = TMP_InputField.ContentType.IntegerNumber;
				tMP_InputField.characterLimit = 14;
				tMP_InputField.SetTextWithoutNotify(initial);
				tMP_InputField.gameObject.SetActive(value: true);
				return tMP_InputField;
			}
			RectTransform rectTransform = Rect(parent, name, Vector2.zero, Vector2.one);
			rectTransform.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.color = Fill;
			Outline(rectTransform.gameObject, new Color(1f, 1f, 1f, 0.5f));
			TMP_InputField tMP_InputField2 = rectTransform.gameObject.AddComponent<TMP_InputField>();
			RectTransform rectTransform2 = Rect(rectTransform, "Text viewport", Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -6f));
			rectTransform2.gameObject.AddComponent<RectMask2D>();
			TMP_Text textComponent = LabelAt(rectTransform2, "Text", "", 23f, Vector2.zero, Vector2.one);
			tMP_InputField2.textViewport = rectTransform2;
			tMP_InputField2.textComponent = textComponent;
			tMP_InputField2.targetGraphic = image;
			tMP_InputField2.characterLimit = 14;
			tMP_InputField2.contentType = TMP_InputField.ContentType.IntegerNumber;
			tMP_InputField2.text = initial;
			return tMP_InputField2;
		}

		private Button MakeButton(RectTransform rect, string label, Action action)
		{
			if (settingsStyle != null)
			{
				Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_apply"), rect, worldPositionStays: false);
				button.name = rect.name;
				ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
				RectTransform obj = (RectTransform)button.transform;
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				obj.offsetMin = Vector2.zero;
				obj.offsetMax = Vector2.zero;
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				UiTitleCase.Apply(componentInChildren, label);
				componentInChildren.enableAutoSizing = true;
				componentInChildren.fontSizeMin = 15f;
				button.interactable = true;
				button.gameObject.SetActive(value: true);
				button.onClick.AddListener(() =>
				{
					action();
				});
				return button;
			}
			Image image = rect.gameObject.AddComponent<Image>();
			image.color = Fill;
			Outline(rect.gameObject, new Color(1f, 1f, 1f, 0.65f));
			Button button2 = rect.gameObject.AddComponent<Button>();
			button2.targetGraphic = image;
			ColorBlock colors = button2.colors;
			colors.highlightedColor = new Color(1.6f, 1.6f, 1.6f, 1f);
			colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
			colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
			button2.colors = colors;
			TMP_Text tMP_Text = LabelAt(rect, "Label", label, 22f, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
			tMP_Text.alignment = TextAlignmentOptions.Center;
			tMP_Text.enableAutoSizing = true;
			tMP_Text.fontSizeMin = 16f;
			tMP_Text.fontSizeMax = 22f;
			button2.onClick.AddListener(() =>
			{
				action();
			});
			return button2;
		}

		private TMP_Text LabelAt(Transform parent, string name, string value, float size, Vector2 min, Vector2 max, Vector2 insetMin = default(Vector2), Vector2 insetMax = default(Vector2))
		{
			TextMeshProUGUI textMeshProUGUI = Rect(parent, name, min, max, insetMin, insetMax).gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = font;
			textMeshProUGUI.text = value;
			textMeshProUGUI.fontSize = size;
			textMeshProUGUI.color = Color.white;
			if (name == "Label" || UiTitleCase.IsAuthoredTitle(name))
			{
				UiTitleCase.Apply(textMeshProUGUI, value);
			}
			if (settingsLabelMaterial != null)
			{
				textMeshProUGUI.fontSharedMaterial = settingsLabelMaterial;
				textMeshProUGUI.fontStyle = FontStyles.Bold;
				textMeshProUGUI.characterSpacing = 2f;
			}
			textMeshProUGUI.alignment = TextAlignmentOptions.MidlineLeft;
			textMeshProUGUI.raycastTarget = false;
			return textMeshProUGUI;
		}

		private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 insetMin = default(Vector2), Vector2 insetMax = default(Vector2))
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			obj.anchorMin = min;
			obj.anchorMax = max;
			obj.offsetMin = insetMin;
			obj.offsetMax = insetMax;
			return obj;
		}

		private static void Outline(GameObject target, Color color)
		{
			RectTransform rectTransform = Rect(target.transform, "Top edge", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -1f));
			RectTransform rectTransform2 = Rect(target.transform, "Bottom edge", Vector2.zero, new Vector2(1f, 0f), default, new Vector2(0f, 1f));
			RectTransform rectTransform3 = Rect(target.transform, "Left edge", Vector2.zero, new Vector2(0f, 1f), default, new Vector2(1f, 0f));
			RectTransform rectTransform4 = Rect(target.transform, "Right edge", new Vector2(1f, 0f), Vector2.one, new Vector2(-1f, 0f));
			RectTransform[] array = new RectTransform[4] { rectTransform, rectTransform2, rectTransform3, rectTransform4 };
			for (int i = 0; i < array.Length; i++)
			{
				Image image = array[i].gameObject.AddComponent<Image>();
				image.color = color;
				image.raycastTarget = false;
			}
		}
	}
}
