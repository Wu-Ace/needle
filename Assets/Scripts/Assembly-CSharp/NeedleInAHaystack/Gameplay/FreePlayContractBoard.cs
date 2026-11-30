using System;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class FreePlayContractBoard : MonoBehaviour
	{
		[SerializeField]
		private Transform presentation;

		[SerializeField]
		private TMP_Text title;

		[SerializeField]
		private TMP_Text[] papers = new TMP_Text[3];

		[SerializeField]
		private Collider[] targets = new Collider[3];

		private static readonly RaycastHit[] Hits = new RaycastHit[32];

		private ProductionCanvasView notifications;

		private float nextRefresh;

		private bool dressed;

		private readonly Transform[] pins = new Transform[3];

		public HaystackDirector Director { get; private set; }

		public Transform PaperTarget(int slot)
		{
			if ((uint)slot >= targets.Length || !(targets[slot] != null))
			{
				return null;
			}
			return targets[slot].transform;
		}

		public static FreePlayContractBoard Create(HaystackDirector director, Transform near)
		{
			FreePlayContractBoard[] array = UnityEngine.Object.FindObjectsByType<FreePlayContractBoard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (FreePlayContractBoard freePlayContractBoard in array)
			{
				if (freePlayContractBoard.gameObject.scene == director.gameObject.scene)
				{
					freePlayContractBoard.Director = director;
					return freePlayContractBoard;
				}
			}
			FreePlayContractBoard freePlayContractBoard2 = CreateAuthored();
			freePlayContractBoard2.Director = director;
			freePlayContractBoard2.transform.SetPositionAndRotation(near.TransformPoint(2.8f, 0f, 0f), near.rotation);
			return freePlayContractBoard2;
		}

		public static FreePlayContractBoard CreateAuthored()
		{
			GameObject gameObject = new GameObject("Free Play Contract Board");
			FreePlayContractBoard freePlayContractBoard = gameObject.AddComponent<FreePlayContractBoard>();
			freePlayContractBoard.presentation = new GameObject("Contract board presentation").transform;
			freePlayContractBoard.presentation.SetParent(gameObject.transform, worldPositionStays: false);
			NeedleCollectionBoard.BuildFrame(freePlayContractBoard.presentation);
			freePlayContractBoard.title = NeedleCollectionBoard.CreateLabel(freePlayContractBoard.presentation, "Contracts title", new Vector3(0f, 1.99f, -0.072f), new Vector2(2.02f, 0.2f), 0.11f);
			for (int i = 0; i < 3; i++)
			{
				GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject2.name = "Contract paper " + (i + 1);
				gameObject2.transform.SetParent(freePlayContractBoard.presentation, worldPositionStays: false);
				gameObject2.transform.localPosition = new Vector3((float)(i - 1) * 0.66f, 1.48f, -0.076f);
				gameObject2.transform.localScale = new Vector3(0.6f, 0.74f, 0.012f);
				gameObject2.GetComponent<Renderer>().sharedMaterial = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
				freePlayContractBoard.targets[i] = gameObject2.GetComponent<Collider>();
				freePlayContractBoard.papers[i] = NeedleCollectionBoard.CreateLabel(freePlayContractBoard.presentation, "Contract text " + i, new Vector3((float)(i - 1) * 0.66f, 1.48f, -0.085f), new Vector2(0.54f, 0.67f), 0.065f);
				freePlayContractBoard.papers[i].color = new Color(0.12f, 0.1f, 0.07f);
			}
			freePlayContractBoard.Refresh();
			return freePlayContractBoard;
		}

		private void Update()
		{
			if (!dressed && Application.isPlaying)
			{
				dressed = true;
				ContractBoardDressing.Apply(presentation, targets, papers, title);
			}
			if (Director == null)
			{
				Director = HaystackDirector.ActiveLocalDirector;
			}
			bool flag = Director != null && Director.IsSpawned && Director.CampaignBoardsAvailable;
			if (presentation != null)
			{
				presentation.gameObject.SetActive(flag);
			}
			if (flag)
			{
				ContractBoardDressing.ApplyNight(ProceduralCampaignLevel.CurrentNightAmount);
			}
			if (!flag)
			{
				notifications?.SetPinnedGameplayNotice("freeplay-contract", null, null);
			}
			else if (!(Time.unscaledTime < nextRefresh))
			{
				nextRefresh = Time.unscaledTime + 0.2f;
				Refresh();
				if (notifications == null)
				{
					notifications = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
				}
				notifications?.SetPinnedGameplayNotice("freeplay-contract", (Director.ContractActive == 0) ? null : ActiveContractText(Director), MinimalUiIcons.Get("MoneySign"));
			}
		}

		private void OnDisable()
		{
			notifications?.SetPinnedGameplayNotice("freeplay-contract", null, null);
		}

		public void Refresh()
		{
			if (title != null)
			{
				title.text = GameLocalization.Text("Contracts");
			}
			double num = ((Director != null) ? Director.ContractBoardOpensIn : 0.0);
			for (int i = 0; i < papers.Length; i++)
			{
				if (num > 0.0)
				{
					SetSlotShown(i, i == 1);
					papers[i].text = ((i == 1) ? CooldownText(num) : string.Empty);
					continue;
				}
				ContractOffer contractOffer = ((Director != null) ? Director.ContractOffer(i) : default(ContractOffer));
				SetSlotShown(i, !contractOffer.IsEmpty);
				if (contractOffer.IsEmpty)
				{
					papers[i].text = string.Empty;
					continue;
				}
				string text = ObjectiveText(contractOffer.Id, contractOffer.Target);
				string text2 = (FreePlayContractPolicy.IsBonus(contractOffer.Id) ? (GameLocalization.Text("Bonus") + "\n") : string.Empty);
				papers[i].text = text2 + text + "\n\n" + EconomyDisplay.MoneyText("Reward: ${0:N0}", (Director != null) ? Director.ContractRewardWithPerks(contractOffer.Reward) : contractOffer.Reward);
			}
		}

		private void SetSlotShown(int slot, bool shown)
		{
			if ((uint)slot < targets.Length && targets[slot] != null && targets[slot].gameObject.activeSelf != shown)
			{
				targets[slot].gameObject.SetActive(shown);
			}
			if ((uint)slot < papers.Length && papers[slot] != null && papers[slot].gameObject.activeSelf != shown)
			{
				papers[slot].gameObject.SetActive(shown);
			}
			if ((uint)slot < pins.Length && !(presentation == null))
			{
				if (pins[slot] == null)
				{
					pins[slot] = presentation.Find("Contract pin " + (slot + 1));
				}
				if (pins[slot] != null && pins[slot].gameObject.activeSelf != shown)
				{
					pins[slot].gameObject.SetActive(shown);
				}
			}
		}

		internal static string CooldownText(double seconds)
		{
			int num = Mathf.CeilToInt((float)seconds);
			return GameLocalization.Format("New contracts in {0}", num / 60 + ":" + (num % 60).ToString("00"));
		}

		internal static string ObjectiveText(int id, int target)
		{
			return GameLocalization.Format(FreePlayContractPolicy.ObjectiveKey(id), FreePlayContractPolicy.IsMoneyTarget(id) ? ((object)EconomyDisplay.Money(target)) : target.ToString("N0"));
		}

		internal static string ActiveContractText(HaystackDirector director)
		{
			int contractActive = director.ContractActive;
			string text = (FreePlayContractPolicy.IsMoneyTarget(contractActive) ? (EconomyDisplay.Money(director.ContractProgress).ToString() + "/$" + EconomyDisplay.Money(director.ContractTarget)) : (director.ContractProgress + "/" + director.ContractTarget));
			string text2 = GameLocalization.Format(FreePlayContractPolicy.ObjectiveKey(contractActive), text);
			double contractSecondsLeft = director.ContractSecondsLeft;
			if (contractSecondsLeft >= 0.0)
			{
				text2 = text2 + "  " + GameLocalization.Format("{0} left", (int)contractSecondsLeft / 60 + ":" + ((int)contractSecondsLeft % 60).ToString("00"));
			}
			return text2;
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out FreePlayContractBoard board, out int slot)
		{
			board = null;
			slot = -1;
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			return TryGetAimed(new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), player.transform, out board, out slot);
		}

		internal static bool TryGetAimed(Ray ray, Transform player, out FreePlayContractBoard board, out int slot)
		{
			board = null;
			slot = -1;
			int num = Physics.RaycastNonAlloc(ray, Hits, 3.5f, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					board = raycastHit.collider.GetComponentInParent<FreePlayContractBoard>();
					slot = ((board != null) ? Array.IndexOf(board.targets, raycastHit.collider) : (-1));
				}
			}
			if (slot >= 0 && board.Director != null)
			{
				return board.Director.CampaignBoardsAvailable;
			}
			return false;
		}
	}
}
