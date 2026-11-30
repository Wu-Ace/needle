using System;
using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack.Gameplay;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class FirstTimeShopTutorial
	{
		private enum Tip
		{
			None = 0,
			Reset = 1,
			Contracts = 2
		}

		private static string preference;

		private static bool initialized;

		private static bool active;

		private static float nextRefresh;

		private static CrewUpgradeTerminal terminal;

		internal static readonly int StepCount = (DailyQuotaPolicy.Enabled ? 5 : 4);

		internal const int GnomeStep = 5;

		private static float firstTickAt = -1f;

		private static float nextInitAttemptAt;

		internal const string StepLabel = "Step {0} of {1}";

		internal const string HayTitle = "Pick up hay";

		internal const string HayBody = "Grab hay from the haystack.";

		internal const string PigTitle = "Sell your hay";

		internal const string PigBody = "Feed your hay to a pig to sell it.";

		internal const string ToolsTitle = "Buy tools";

		internal const string ToolsBody = "Follow the arrows to buy tools.";

		internal const string ShopTitle = "Visit the online shop";

		internal const string ShopBody = "Follow the arrows to the computer.";

		internal const string GnomeTitle = "Pay the gnome";

		internal const string GnomeBody = "Pay the gnome before the storm.";

		internal const string ShopCallout = "Buy new equipment and machines here.";

		internal const string CashCallout = "Your crew's shared money.";

		internal const string DoneLabel = "Tutorial complete";

		internal const string DoneTitle = "You're all set";

		internal const string DoneBody = "Collect hay, earn money and dig out the needle.";

		private const float DoneSeconds = 7f;

		internal const string TipLabel = "Tip";

		internal const string ResetTipTitle = "Haystack buttons";

		internal const string ResetTipRoute = "Follow the arrows to the haystack buttons.";

		internal const string ResetTipBody = "These two buttons control the haystack:";

		internal const string ContractsTipTitle = "Contracts";

		internal const string ContractsTipRoute = "Follow the arrows to the contract board.";

		internal const string ContractsTipBody = "Take a contract from the board and complete it for extra money.";

		internal const string SkipHint = "Hold {0} to skip the tutorial";

		internal const float SkipHoldSeconds = 1f;

		private const float TipArriveDistance = 4.5f;

		private const float TipReadSeconds = 12f;

		private static Tip tip;

		private static Transform tipTarget;

		private static bool tipArrows;

		private static float tipArrivedAt = -1f;

		private static float nextTipRefresh;

		internal static string SkipKeyToken = "ESC";

		internal const int SkipKeyGlyphPercent = 165;

		private static float doneUntil = -1f;

		private static bool guideArrows;

		private static bool toolsArrows;

		private static int step = 1;

		private static int gnomeDay;

		private static bool gnomeDayFailed;

		private static GnomeTributeStatue gnome;

		private static bool pigFed;

		private static bool menuSeen;

		private static bool menuStartedOnShop;

		private static Transform toolsTarget;

		internal static bool AllowTransientRunsForTesting;

		private static bool restartRequested;

		private static bool besideComputer;

		internal static bool Active
		{
			get
			{
				if (active)
				{
					return FullGameFeatures.Enabled;
				}
				return false;
			}
		}

		internal static bool Finished
		{
			get
			{
				if (FullGameFeatures.Enabled)
				{
					if (initialized)
					{
						return !Active;
					}
					return false;
				}
				return true;
			}
		}

		internal static bool ReadyForQuota
		{
			get
			{
				if (!Application.isPlaying || !FullGameFeatures.Enabled)
				{
					return true;
				}
				if (initialized)
				{
					if (Active)
					{
						return step >= 5;
					}
					return true;
				}
				if (firstTickAt >= 0f)
				{
					return Time.unscaledTime - firstTickAt > 20f;
				}
				return false;
			}
		}

		internal static bool CardShown { get; private set; }

		private static bool TutorialsSkipped
		{
			get
			{
				if (!string.IsNullOrEmpty(preference))
				{
					return global::RecoveryPrefs.GetInt(preference + "-skipped", 0) == 1;
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			preference = null;
			initialized = (active = (restartRequested = (guideArrows = (toolsArrows = false))));
			terminal = null;
			toolsTarget = null;
			gnome = null;
			nextRefresh = 0f;
			doneUntil = -1f;
			nextInitAttemptAt = 0f;
			gnomeDay = 0;
			gnomeDayFailed = false;
			step = 1;
			pigFed = (menuSeen = (menuStartedOnShop = false));
			tip = Tip.None;
			tipTarget = null;
			tipArrows = false;
			tipArrivedAt = -1f;
			nextTipRefresh = 0f;
			CardShown = false;
		}

		internal static void Restart()
		{
			restartRequested = true;
			initialized = false;
			nextInitAttemptAt = 0f;
			doneUntil = -1f;
			nextRefresh = 0f;
		}

		internal static bool ShouldOffer(int savedState, bool previousPlay)
		{
			return savedState switch
			{
				1 => true, 
				2 => false, 
				_ => !previousPlay, 
			};
		}

		internal static void Tick(CampaignProgressService progress, ProductionCanvasView view, PhysicsPlayerController player, bool gameplay)
		{
			if ((Application.isPlaying && firstTickAt < 0f) & gameplay)
			{
				firstTickAt = Time.unscaledTime;
			}
			if (!Application.isPlaying || !FullGameFeatures.Enabled || progress == null || RoyaleSession.IsActive || (progress.IsTransientSmokeRun && !AllowTransientRunsForTesting))
			{
				return;
			}
			if (!initialized)
			{
				if (Time.unscaledTime < nextInitAttemptAt)
				{
					return;
				}
				nextInitAttemptAt = Time.unscaledTime + 2f;
				string text = "local";
				SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
				if (steamLobbySessionAdapter == null || !steamLobbySessionAdapter.IsAvailable)
				{
					return;
				}
				text = SteamUser.GetSteamID().m_SteamID.ToString();
				preference = "first-shop-tutorial-" + text;
				if (restartRequested)
				{
					global::RecoveryPrefs.SetInt(preference, 1);
					global::RecoveryPrefs.SetInt(preference + "-step", 1);
					string[] array = new string[3] { "-skipped", "-tip-reset", "-tip-contracts" };
					foreach (string text2 in array)
					{
						global::RecoveryPrefs.DeleteKey(preference + text2);
					}
					global::RecoveryPrefs.Save();
					restartRequested = false;
				}
				step = Mathf.Clamp(global::RecoveryPrefs.GetInt(preference + "-step", 1), 1, 5);
				pigFed = (menuSeen = (menuStartedOnShop = false));
				int num = global::RecoveryPrefs.GetInt(preference, 0);
				bool flag = false;
				if (num == 0)
				{
					for (int j = 0; j < 50; j++)
					{
						flag |= progress.GetSlotSummary(j).Occupied;
					}
					string path = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles");
					try
					{
						if (Directory.Exists(path))
						{
							foreach (string item in Directory.EnumerateDirectories(path, (text == "local") ? "local*" : ("steam_*_" + text)))
							{
								string path2 = Path.Combine(item, "hay-harvest.json");
								if (File.Exists(path2))
								{
									HayHarvestProgress hayHarvestProgress = JsonUtility.FromJson<HayHarvestProgress>(File.ReadAllText(path2));
									flag |= hayHarvestProgress != null && hayHarvestProgress.Total > 0;
								}
							}
						}
					}
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
					{
						flag = true;
					}
				}
				active = ShouldOffer(num, flag);
				initialized = true;
				if (!active && num != 2)
				{
					global::RecoveryPrefs.SetInt(preference, 2);
					global::RecoveryPrefs.Save();
				}
			}
			bool flag2 = !Active && Time.unscaledTime < doneUntil;
			bool flag3 = CrewUpgradeMenu.Active != null && CrewUpgradeMenu.Active.TutorialMenuOpen;
			if (((!Active && !flag2) & gameplay) && player != null && player.IsSpawned && Time.unscaledTime >= nextTipRefresh)
			{
				nextTipRefresh = Time.unscaledTime + 0.5f;
				ChooseTip(player);
			}
			bool flag4 = !Active && !flag2 && tip != Tip.None && !flag3;
			if ((!Active && !flag2 && !flag4) || !gameplay || player == null || !player.IsSpawned || player.IsCollapsed || view == null || (!view.TutorialOverlayAllowed && !flag3))
			{
				guideArrows = (toolsArrows = (tipArrows = false));
				CardShown = false;
				view?.SetShopTutorialMarker(null, Vector3.zero);
				view?.SetPinnedGameplayNotice("first-shop", null, null);
				TutorialOverlay.HideAll();
				return;
			}
			if (Active && global::RecoveryPrefs.GetInt(preference, 0) == 0)
			{
				global::RecoveryPrefs.SetInt(preference, 1);
				global::RecoveryPrefs.Save();
			}
			TutorialOverlay tutorialOverlay = TutorialOverlay.Ensure(view);
			if (tutorialOverlay == null)
			{
				return;
			}
			view.SetPinnedGameplayNotice("first-shop", null, null);
			CardShown = !flag2;
			tutorialOverlay.SetFooter(flag2 ? string.Empty : SkipText());
			if (flag4)
			{
				guideArrows = (toolsArrows = false);
				tutorialOverlay.BeginHighlights();
				TickTip(tutorialOverlay, view, player);
				tutorialOverlay.EndHighlights();
				return;
			}
			if (flag2)
			{
				guideArrows = (toolsArrows = false);
				view.SetShopTutorialMarker(null, Vector3.zero);
				tutorialOverlay.ShowStep(GameLocalization.Text("Tutorial complete"), GameLocalization.Text("You're all set"), GameLocalization.Text("Collect hay, earn money and dig out the needle."), flag3);
				tutorialOverlay.BeginHighlights();
				tutorialOverlay.EndHighlights();
				return;
			}
			if (Time.unscaledTime >= nextRefresh)
			{
				nextRefresh = Time.unscaledTime + 0.5f;
				if (terminal == null || terminal.gameObject.scene != player.gameObject.scene)
				{
					terminal = null;
					CrewUpgradeTerminal[] array2 = UnityEngine.Object.FindObjectsByType<CrewUpgradeTerminal>(FindObjectsSortMode.None);
					foreach (CrewUpgradeTerminal crewUpgradeTerminal in array2)
					{
						if (crewUpgradeTerminal.gameObject.scene == player.gameObject.scene && crewUpgradeTerminal.Director != null)
						{
							terminal = crewUpgradeTerminal;
							break;
						}
					}
					if (terminal != null)
					{
						QuotaGroundTrail.Guide(terminal.transform, () => guideArrows);
					}
				}
				if (toolsTarget == null || toolsTarget.gameObject.scene != player.gameObject.scene)
				{
					toolsTarget = FindToolsArea(player);
					if (toolsTarget != null)
					{
						QuotaGroundTrail.Guide(toolsTarget, () => toolsArrows);
					}
				}
			}
			CrewUpgradeMenu crewUpgradeMenu = CrewUpgradeMenu.Active;
			bool flag5 = (besideComputer = crewUpgradeMenu != null && crewUpgradeMenu.TutorialMenuOpen);
			guideArrows = (toolsArrows = false);
			view.SetShopTutorialMarker(null, Vector3.zero);
			tutorialOverlay.BeginHighlights();
			switch (step)
			{
			case 1:
				if (HoldsHay(player))
				{
					Advance(2);
					goto case 2;
				}
				Show(tutorialOverlay, 1, "Pick up hay", "Grab hay from the haystack.");
				break;
			case 2:
				if (pigFed)
				{
					Advance(3);
					goto case 3;
				}
				Show(tutorialOverlay, 2, "Sell your hay", "Feed your hay to a pig to sell it.");
				break;
			case 3:
				if (toolsTarget == null || Vector3.Distance(player.transform.position, toolsTarget.position) < 5f)
				{
					Advance(4);
					goto case 4;
				}
				toolsArrows = true;
				view.SetShopTutorialMarker(player.ViewCamera, toolsTarget.position + Vector3.up * 1.5f, "Tools");
				Show(tutorialOverlay, 3, "Buy tools", "Follow the arrows to buy tools.");
				break;
			case 4:
				if (terminal == null)
				{
					break;
				}
				if (flag5)
				{
					if (!menuSeen)
					{
						menuSeen = true;
						menuStartedOnShop = crewUpgradeMenu.TutorialShopTabOpen;
					}
					if (crewUpgradeMenu.TutorialShopTabOpen != menuStartedOnShop)
					{
						Advance(5);
						break;
					}
					Show(tutorialOverlay, 4, "Visit the online shop", "Follow the arrows to the computer.", menuOpen: true);
					tutorialOverlay.Highlight(crewUpgradeMenu.TutorialCash, GameLocalization.Text("Your crew's shared money."), primary: false);
					if (!crewUpgradeMenu.TutorialShopTabOpen)
					{
						tutorialOverlay.Highlight(crewUpgradeMenu.TutorialShopTab, GameLocalization.Text("Buy new equipment and machines here."), primary: true);
					}
					break;
				}
				if (menuSeen)
				{
					Advance(5);
					goto case 5;
				}
				guideArrows = !(Vector3.Distance(player.transform.position, terminal.transform.position) < 5f);
				view.SetShopTutorialMarker(player.ViewCamera, terminal.transform.position + Vector3.up * 1.5f);
				Show(tutorialOverlay, 4, "Visit the online shop", "Follow the arrows to the computer.");
				break;
			case 5:
				TickGnomeStep(tutorialOverlay, view, player);
				break;
			}
			tutorialOverlay.EndHighlights();
		}

		private static void TickGnomeStep(TutorialOverlay overlay, ProductionCanvasView view, PhysicsPlayerController player)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null || activeLocalDirector.gameObject.scene != player.gameObject.scene)
			{
				overlay.HideStep();
				return;
			}
			if (!DailyQuotaPolicy.Enabled || activeLocalDirector.IsFreePlay || activeLocalDirector.IsCompetitive)
			{
				Complete();
				return;
			}
			DailyQuotaState dailyQuota = activeLocalDirector.DailyQuota;
			if (dailyQuota.Day <= 0)
			{
				overlay.HideStep();
				return;
			}
			if (gnomeDay == 0)
			{
				gnomeDay = dailyQuota.Day;
			}
			if (dailyQuota.Failed)
			{
				gnomeDayFailed = true;
			}
			if (dailyQuota.Day != gnomeDay)
			{
				if (!gnomeDayFailed)
				{
					Complete();
					return;
				}
				gnomeDay = dailyQuota.Day;
				gnomeDayFailed = false;
			}
			if (!activeLocalDirector.DailyQuotaVisible || !dailyQuota.IsPaymentWindow(activeLocalDirector.DailyQuotaNow))
			{
				overlay.HideStep();
				return;
			}
			if (gnome == null || gnome.gameObject.scene != player.gameObject.scene)
			{
				gnome = null;
				GnomeTributeStatue[] array = UnityEngine.Object.FindObjectsByType<GnomeTributeStatue>(FindObjectsSortMode.None);
				foreach (GnomeTributeStatue gnomeTributeStatue in array)
				{
					if (gnomeTributeStatue.gameObject.scene == player.gameObject.scene)
					{
						gnome = gnomeTributeStatue;
						break;
					}
				}
			}
			if (gnome != null)
			{
				view.SetShopTutorialMarker(player.ViewCamera, gnome.transform.position + Vector3.up * 2f, "Pay the gnome");
			}
			Show(overlay, 5, "Pay the gnome", "Pay the gnome before the storm.");
		}

		private static string SkipText()
		{
			string text = InputGlyphText.Format("[" + SkipKeyToken + "]");
			if (text.StartsWith("[", StringComparison.Ordinal))
			{
				text = ControllerInputIcons.Fallback(SkipKeyToken);
			}
			return GameLocalization.Format("Hold {0} to skip the tutorial", "<size=" + 165 + "%>" + text + "</size>");
		}

		private static string Seen(string name)
		{
			return preference + "-tip-" + name;
		}

		private static void ChooseTip(PhysicsPlayerController player)
		{
			Tip previous = tip;
			tip = Tip.None;
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (string.IsNullOrEmpty(preference) || TutorialsSkipped || activeLocalDirector == null || !activeLocalDirector.IsSpawned || activeLocalDirector.gameObject.scene != player.gameObject.scene || activeLocalDirector.IsCompetitive || activeLocalDirector.IsImpossible)
			{
				return;
			}
			if (activeLocalDirector.IsFreePlay && global::RecoveryPrefs.GetInt(Seen("reset"), 0) == 0 && !activeLocalDirector.IsPileResetting)
			{
				FreePlayResetControl[] array = UnityEngine.Object.FindObjectsByType<FreePlayResetControl>(FindObjectsSortMode.None);
				foreach (FreePlayResetControl freePlayResetControl in array)
				{
					if (freePlayResetControl.gameObject.scene == player.gameObject.scene)
					{
						Target(Tip.Reset, freePlayResetControl.transform);
						return;
					}
				}
			}
			if (!activeLocalDirector.CampaignBoardsAvailable || global::RecoveryPrefs.GetInt(Seen("contracts"), 0) != 0)
			{
				return;
			}
			FreePlayContractBoard[] array2 = UnityEngine.Object.FindObjectsByType<FreePlayContractBoard>(FindObjectsSortMode.None);
			foreach (FreePlayContractBoard freePlayContractBoard in array2)
			{
				if (freePlayContractBoard.gameObject.scene == player.gameObject.scene && freePlayContractBoard.Director == activeLocalDirector)
				{
					Target(Tip.Contracts, freePlayContractBoard.transform);
					break;
				}
			}
			void Target(Tip next, Transform target)
			{
				tip = next;
				if (next != previous)
				{
					tipArrivedAt = -1f;
				}
				if (tipTarget != target)
				{
					tipTarget = target;
					QuotaGroundTrail.Guide(target, () => tipArrows);
				}
			}
		}

		private static void TickTip(TutorialOverlay overlay, ProductionCanvasView view, PhysicsPlayerController player)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (tipTarget == null || activeLocalDirector == null)
			{
				tip = Tip.None;
				overlay.HideStep();
				return;
			}
			bool flag = tip == Tip.Reset;
			string text = GameLocalization.Text("Tip");
			string title = GameLocalization.Text(flag ? "Haystack buttons" : "Contracts");
			if (tipArrivedAt < 0f && Vector3.Distance(player.transform.position, tipTarget.position) < 4.5f)
			{
				tipArrivedAt = Time.unscaledTime;
			}
			if (tipArrivedAt < 0f)
			{
				tipArrows = true;
				view.SetShopTutorialMarker(player.ViewCamera, tipTarget.position + Vector3.up * 1.6f, flag ? "Reset haystack" : "Contracts");
				overlay.ShowStep(text, title, GameLocalization.Text(flag ? "Follow the arrows to the haystack buttons." : "Follow the arrows to the contract board."));
				return;
			}
			tipArrows = false;
			view.SetShopTutorialMarker(null, Vector3.zero);
			overlay.ShowStep(text, title, GameLocalization.Text(flag ? "These two buttons control the haystack:" : "Take a contract from the board and complete it for extra money."));
			if (flag)
			{
				overlay.Note(GameLocalization.Text("Reset haystack") + ": " + activeLocalDirector.PileResetStatus);
				LooseHayClearControl[] array = UnityEngine.Object.FindObjectsByType<LooseHayClearControl>(FindObjectsSortMode.None);
				foreach (LooseHayClearControl looseHayClearControl in array)
				{
					if (looseHayClearControl.gameObject.scene == player.gameObject.scene)
					{
						overlay.Note(GameLocalization.Text(looseHayClearControl.Action) + ": " + GameLocalization.Text("Removes all loose hay, including hay on conveyors. Rare hay and needles are kept."));
						break;
					}
				}
				FindsClearControl[] array2 = UnityEngine.Object.FindObjectsByType<FindsClearControl>(FindObjectsSortMode.None);
				foreach (FindsClearControl findsClearControl in array2)
				{
					if (findsClearControl.gameObject.scene == player.gameObject.scene)
					{
						overlay.Note(GameLocalization.Text(findsClearControl.Action) + ": " + GameLocalization.Text("Sells the kinds of dug-up finds you choose. Finds you hold or display are kept."));
						break;
					}
				}
			}
			bool flag2 = (flag ? activeLocalDirector.IsPileResetting : (activeLocalDirector.ContractActive != 0));
			if (Time.unscaledTime - tipArrivedAt > 12f || (flag2 && Time.unscaledTime - tipArrivedAt > 1.5f))
			{
				global::RecoveryPrefs.SetInt(Seen(flag ? "reset" : "contracts"), 1);
				global::RecoveryPrefs.Save();
				tip = Tip.None;
				tipArrivedAt = -1f;
				nextTipRefresh = Time.unscaledTime + 3f;
				overlay.HideStep();
			}
		}

		internal static void SkipAll()
		{
			active = false;
			doneUntil = -1f;
			guideArrows = (toolsArrows = (tipArrows = false));
			tip = Tip.None;
			tipArrivedAt = -1f;
			CardShown = false;
			if (!string.IsNullOrEmpty(preference))
			{
				global::RecoveryPrefs.SetInt(preference, 2);
				string[] array = new string[3] { "-skipped", "-tip-reset", "-tip-contracts" };
				foreach (string text in array)
				{
					global::RecoveryPrefs.SetInt(preference + text, 1);
				}
				global::RecoveryPrefs.Save();
			}
			TutorialOverlay.HideAll();
		}

		private static void Show(TutorialOverlay overlay, int number, string title, string body, bool menuOpen = false)
		{
			overlay.ShowStep(GameLocalization.Format("Step {0} of {1}", number, StepCount), GameLocalization.Text(title), GameLocalization.Text(body), menuOpen || besideComputer);
		}

		private static void Advance(int next)
		{
			step = next;
			if (!string.IsNullOrEmpty(preference))
			{
				global::RecoveryPrefs.SetInt(preference + "-step", next);
				global::RecoveryPrefs.Save();
			}
		}

		private static void Complete()
		{
			active = false;
			guideArrows = (toolsArrows = false);
			doneUntil = Time.unscaledTime + 7f;
			if (!string.IsNullOrEmpty(preference))
			{
				global::RecoveryPrefs.SetInt(preference, 2);
				global::RecoveryPrefs.Save();
			}
		}

		private static bool HoldsHay(PhysicsPlayerController player)
		{
			HandheldItemController component = player.GetComponent<HandheldItemController>();
			if (component == null)
			{
				return false;
			}
			HandSide[] array = new HandSide[2]
			{
				HandSide.Right,
				HandSide.Left
			};
			foreach (HandSide hand in array)
			{
				if (component.GetHeldItem(hand) is HayPiecePickup { IsHeld: not false, IsNeedle: false })
				{
					return true;
				}
			}
			return false;
		}

		private static Transform FindToolsArea(PhysicsPlayerController player)
		{
			List<HayToolStationMarker> list = new List<HayToolStationMarker>();
			HayToolStationMarker.CopyActiveStations(list);
			Transform transform = null;
			foreach (HayToolStationMarker item in list)
			{
				if (item == null || item.gameObject.scene != player.gameObject.scene)
				{
					continue;
				}
				if (item.Tool == HayTool.Pitchfork)
				{
					return item.transform;
				}
				if (transform == null)
				{
					HayTool tool = item.Tool;
					if (tool == HayTool.Shovel || tool == HayTool.Bucket)
					{
						transform = item.transform;
					}
				}
			}
			return transform;
		}

		internal static void NotePigFed()
		{
			if (Active && step == 2)
			{
				pigFed = true;
			}
		}

		internal static void PurchaseSucceeded()
		{
		}
	}
}
