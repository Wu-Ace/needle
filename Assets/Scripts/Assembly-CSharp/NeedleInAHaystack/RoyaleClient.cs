using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleClient : MonoBehaviour
	{
		internal const string SupplyIcon = "RoyaleSupplyDrop";

		internal const string PlayersIcon = "RoyalePlayers";

		internal const string KnockoutIcon = "RoyaleKnockout";

		internal const string RespawnIcon = "RoyaleRespawn";

		internal const string WinnerIcon = "RoyaleWinner";

		internal const string NeedleIcon = "Needle";

		internal const string TimerIcon = "SessionTimer";

		private static RoyaleClient instance;

		private HaystackDirector director;

		private RoyaleHud hud;

		private RoyaleArenaVisuals arena;

		private RoyaleSpectatorCamera spectator;

		private RoyaleSupplyPlane supplyPlane;

		private RoyaleVictoryOverlay victory;

		private RoyalePhase shownPhase;

		private ushort shownMatch;

		internal static RoyaleClient Instance => instance;

		internal HaystackDirector Director => director;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		internal static void Ensure(HaystackDirector source)
		{
			if (source == null || RoyaleSession.IsDedicatedServer)
			{
				return;
			}
			if (instance != null)
			{
				if (instance.director == source)
				{
					return;
				}
				UnityEngine.Object.Destroy(instance.gameObject);
			}
			GameObject obj = new GameObject("Needle Royale (client)")
			{
				hideFlags = HideFlags.DontSaveInEditor
			};
			SceneManager.MoveGameObjectToScene(obj, source.gameObject.scene);
			instance = obj.AddComponent<RoyaleClient>();
			instance.director = source;
			instance.shownMatch = source.RoyaleMatch.Match;
			instance.shownPhase = source.RoyaleMatch.PhaseValue;
		}

		internal static void HandleEvent(HaystackDirector source, RoyaleEventKind kind, ulong first, ulong second, Vector3 at)
		{
			if (source == null || RoyaleSession.IsDedicatedServer || source.NetworkManager == null || !source.IsClient)
			{
				return;
			}
			Ensure(source);
			ulong localClientId = source.NetworkManager.LocalClientId;
			RoyaleMatchState royaleMatch = source.RoyaleMatch;
			string text = Mathf.RoundToInt(royaleMatch.HoldSecondsOrDefault).ToString(GameLocalization.Culture);
			switch (kind)
			{
			case RoyaleEventKind.MatchStarting:
				Feed(GameLocalization.Text("Needle Royale starts soon!"), "SessionTimer", "royale_starting_" + royaleMatch.Match);
				break;
			case RoyaleEventKind.MatchStarted:
				Feed(GameLocalization.Format("One needle is hidden in the haystack. Dig it out and hold it for {0} seconds to win!", text), "Needle", "royale_started_" + royaleMatch.Match);
				instance?.hud?.Flash(GameLocalization.Text("DIG OUT THE NEEDLE"), RoyaleHud.Searching);
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.QuotaWarning, 0.7f, 1.1f);
				break;
			case RoyaleEventKind.NeedleUncovered:
				if (first == localClientId)
				{
					Feed(GameLocalization.Text("You dug out the needle! Grab it!"), "Needle", "royale_uncovered_" + royaleMatch.Match);
					GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.NeedleReveal, 1.05f);
				}
				break;
			case RoyaleEventKind.NeedleTaken:
				Feed((first == localClientId) ? GameLocalization.Format("You have the needle! Hold it in hand for {0} seconds.", text) : GameLocalization.Format("{0} has the needle!", RoyaleHud.NameOf(source, first)), "Needle", "royale_taken_" + first + "_" + Time.frameCount);
				if (first == localClientId)
				{
					GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.NeedleReveal, 0.8f, 1.2f);
				}
				break;
			case RoyaleEventKind.NeedleDropped:
				Feed((first == localClientId) ? GameLocalization.Text("You dropped the needle!") : GameLocalization.Format("{0} dropped the needle!", RoyaleHud.NameOf(source, first)), "Needle", "royale_dropped_" + first + "_" + Time.frameCount);
				break;
			case RoyaleEventKind.Knockout:
			{
				string text2 = RoyaleHud.NameOf(source, second);
				string text3 = ((first == ulong.MaxValue) ? GameLocalization.Format("{0} was knocked out", text2) : ((first == localClientId) ? GameLocalization.Format("You knocked out {0}", text2) : ((second == localClientId) ? GameLocalization.Format("{0} knocked you out", RoyaleHud.NameOf(source, first)) : GameLocalization.Format("{0} knocked out {1}", RoyaleHud.NameOf(source, first), text2))));
				if (first == localClientId || second == localClientId || source.RoyalePlayers.Count <= 12)
				{
					Feed(text3, "RoyaleKnockout", "royale_ko_" + first + "_" + second + "_" + Time.frameCount);
				}
				break;
			}
			case RoyaleEventKind.Respawned:
				if (first == localClientId)
				{
					Feed(GameLocalization.Text("You are back in the match!"), "RoyaleRespawn", "royale_back_" + Time.frameCount);
				}
				break;
			case RoyaleEventKind.SupplyPlane:
				Feed(GameLocalization.Text("Incoming supply drop"), "RoyaleSupplyDrop", "royale_supply_" + Time.frameCount);
				break;
			case RoyaleEventKind.SupplyCrate:
				instance?.supplyPlane?.AttachParachute(first);
				break;
			}
		}

		internal static void Notice(string text, string key, string icon = "RoyalePlayers")
		{
			Feed(text, icon, key);
		}

		internal static Sprite Icon(string name)
		{
			if (!(name == "Needle"))
			{
				if (name == "SessionTimer")
				{
					return global::RecoveryArt.LoadSprite("UI/MinimalIcons/SessionTimer");
				}
				return MinimalUiIcons.Get(name);
			}
			return global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/Needle");
		}

		private static void Feed(string text, string icon, string key)
		{
			GameplayNotificationStack gameplayNotificationStack = UnityEngine.Object.FindFirstObjectByType<GameplayNotificationStack>();
			if (!(gameplayNotificationStack == null))
			{
				gameplayNotificationStack.Show(text, Icon(icon) ?? MinimalUiIcons.Get("CrewUpgrade"), key);
			}
		}

		private static Vector3 ListenerPoint(Vector3 fallback)
		{
			AudioListener audioListener = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
			if (!(audioListener != null))
			{
				return fallback;
			}
			return audioListener.transform.position;
		}

		private void Update()
		{
			if (director == null || !director.IsSpawned || !director.IsRoyaleMatch || !RoyaleSession.IsActive)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			RoyaleMatchState royaleMatch = director.RoyaleMatch;
			double royaleNow = director.RoyaleNow;
			ulong num = ((director.NetworkManager != null) ? director.NetworkManager.LocalClientId : ulong.MaxValue);
			RoyalePlayerState royalePlayerState = (director.TryGetRoyaleEntry(num, out var entry) ? entry.StateValue : RoyalePlayerState.Waiting);
			if ((object)hud == null)
			{
				hud = RoyaleHud.Create();
			}
			if ((object)arena == null)
			{
				arena = base.gameObject.AddComponent<RoyaleArenaVisuals>();
			}
			if ((object)spectator == null)
			{
				spectator = base.gameObject.AddComponent<RoyaleSpectatorCamera>();
			}
			if ((object)supplyPlane == null)
			{
				supplyPlane = base.gameObject.AddComponent<RoyaleSupplyPlane>();
			}
			if ((object)victory == null)
			{
				victory = RoyaleVictoryOverlay.Create();
			}
			if (royaleMatch.PhaseValue != shownPhase || royaleMatch.Match != shownMatch)
			{
				bool num2 = royaleMatch.PhaseValue == RoyalePhase.Victory && (shownPhase != RoyalePhase.Victory || royaleMatch.Match != shownMatch);
				shownPhase = royaleMatch.PhaseValue;
				shownMatch = royaleMatch.Match;
				if (num2)
				{
					AnnounceWinner(royaleMatch, num);
				}
			}
			arena.Present(director, royaleMatch);
			supplyPlane.Present(royaleMatch, royaleNow);
			spectator.SetWatching(RoyaleRules.IsWatching(royalePlayerState) && royaleMatch.PhaseValue != RoyalePhase.Victory, director, royaleMatch);
			hud?.Present(director, royaleMatch, royalePlayerState, entry, royaleNow);
			victory?.Present(royaleMatch, num, royaleNow);
			if (royalePlayerState == RoyalePlayerState.Down && entry.RespawnAt > 0.0)
			{
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include)?.SetNeedleDeathNote(GameLocalization.Format("Respawning in {0}", Mathf.CeilToInt((float)Math.Max(0.0, entry.RespawnAt - royaleNow))), 0.3f);
			}
		}

		private static void AnnounceWinner(RoyaleMatchState match, ulong local)
		{
			UnityEngine.Object.FindFirstObjectByType<GameplayNotificationStack>()?.Clear();
			if (match.Winner != ulong.MaxValue)
			{
				Feed((match.Winner == local) ? GameLocalization.Text("You win Needle Royale!") : GameLocalization.Format("{0} wins Needle Royale!", GameLocalization.PlayerText(match.WinnerName.ToString())), "RoyaleWinner", "royale_winner_" + match.Match);
			}
		}

		private void OnDestroy()
		{
			if (hud != null)
			{
				UnityEngine.Object.Destroy(hud.gameObject);
			}
			if (victory != null)
			{
				UnityEngine.Object.Destroy(victory.gameObject);
			}
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
