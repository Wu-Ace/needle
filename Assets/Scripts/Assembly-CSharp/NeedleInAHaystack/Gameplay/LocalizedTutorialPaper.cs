using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class LocalizedTutorialPaper : MonoBehaviour
	{
		private Renderer page;

		private SearchPileMode mode;

		private new GameObject print;

		private TextMeshPro heading;

		private readonly TextMeshPro[] steps = new TextMeshPro[5];

		private readonly TextMeshPro[] numbers = new TextMeshPro[5];

		private bool renderedSolo;

		private bool renderedNeedles;

		private int renderedMode;

		private float nextCrewCheck;

		private static int GuideMode
		{
			get
			{
				if (!(CompetitiveRace.Active != null))
				{
					HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
					if ((object)activeLocalDirector == null || !activeLocalDirector.IsFreePlay)
					{
						return 0;
					}
					if (!activeLocalDirector.HasMultipleHaystacks)
					{
						return 1;
					}
					return 3;
				}
				return 2;
			}
		}

		private static bool IsSolo => ((HaystackDirector.ActiveLocalDirector != null) ? HaystackDirector.ActiveLocalDirector.TargetPlayerCount : ((!(CampaignProgressService.Instance != null)) ? 1 : CampaignProgressService.Instance.ActiveNeedleTargetPlayerCount)) == 1;

		public void Configure(Renderer pageRenderer, SearchPileMode pileMode)
		{
			page = pageRenderer;
			mode = pileMode;
			Refresh();
		}

		private void OnEnable()
		{
			GameLocalization.LanguageChanged += Refresh;
			Refresh();
		}

		private void OnDisable()
		{
			GameLocalization.LanguageChanged -= Refresh;
		}

		private void Update()
		{
			if (!(Time.unscaledTime < nextCrewCheck))
			{
				nextCrewCheck = Time.unscaledTime + 0.5f;
				if (renderedSolo != IsSolo || renderedMode != GuideMode || renderedNeedles != NeedleStackLook.Active)
				{
					Refresh();
				}
			}
		}

		private void Refresh()
		{
			if (page == null)
			{
				return;
			}
			page.sharedMaterial = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
			if (print == null)
			{
				print = new GameObject("Localized tutorial print");
				print.layer = base.gameObject.layer;
				print.transform.SetParent(base.transform, worldPositionStays: false);
				print.transform.localPosition = new Vector3(-0.23f, 0.32f, -0.004f);
				print.transform.localScale = Vector3.one * 0.00044921876f;
				heading = Label("Heading", 78f, 52f, 868f, 130f, 94f);
				for (int i = 0; i < steps.Length; i++)
				{
					numbers[i] = Label("Step number " + i, 78f, 225f, 62f, 100f, 46f);
					steps[i] = Label("Step " + i, 146f, 225f, 800f, 250f, 46f);
				}
			}
			print.SetActive(value: true);
			GameUiTypography.Apply(heading);
			heading.text = GameLocalization.Text("Guide");
			renderedSolo = IsSolo;
			renderedMode = GuideMode;
			renderedNeedles = NeedleStackLook.Active;
			string[] array = SourceStepsForSession(mode, renderedSolo, renderedMode);
			float num = 225f;
			for (int j = 0; j < steps.Length; j++)
			{
				numbers[j].gameObject.SetActive(j < array.Length);
				steps[j].gameObject.SetActive(j < array.Length);
				if (j < array.Length)
				{
					GameUiTypography.Apply(numbers[j]);
					GameUiTypography.Apply(steps[j]);
					numbers[j].text = j + 1 + ".";
					steps[j].text = GuideText(array[j]);
					numbers[j].rectTransform.anchoredPosition = new Vector2(78f, 0f - num);
					steps[j].rectTransform.anchoredPosition = new Vector2(146f, 0f - num);
					num += Mathf.Max(150f, steps[j].GetPreferredValues(steps[j].text, 800f, 250f).y + 48f);
				}
			}
		}

        public static string GuideText(string key)
        {
            bool chinese = GameLocalization.CurrentCode == "zh-Hans";
            if (!chinese && GameLocalization.CurrentCode != "en")
                return GameLocalization.Text(key);
            return key switch
            {
                "Find one tiny needle in this enormous pile of hay." => chinese ? "先用手扒开草堆。看见针尖时，伸手拾起整根针。" : "Open a gap in the hay by hand. Pick up the needle when you spot it.",
                "Pull out hay. Feed it to the pigs to earn your first dollars." => chinese ? "把拔出的干草拿去喂猪，赚第一笔工具钱。" : "Carry loose hay to the pigs to earn money.",
                "Buy tools and a shredder at the market to clear bigger chunks." => chinese ? "去集市买工具，每次能清掉更多草。" : "Spend your earnings at the market. Tools clear more hay at a time.",
                "Help your friends. If someone goes down, revive them." => chinese ? "看见队友倒地，先救起对方再继续挖。" : "Revive fallen teammates so they can keep digging.",
                "Find the one white goose hiding among the yellow ducks." => chinese ? "在黄鸭之间找白色羽毛，留下那只白鹅。" : "Look for white feathers among the yellow ducks. Keep the goose safe.",
                "Drop ducks into the lake to earn your first dollars." => chinese ? "把黄鸭带到湖边，丢进水里赚钱。" : "Take yellow ducks to the lake and drop them in for cash.",
                "Buy a shredder and tools at the market to clear the pile." => chinese ? "用赚来的钱去集市买工具或粉碎机，加快清理黄鸭。" : "Buy tools or a shredder at the market to clear ducks faster.",
                "One teammate starts with a needle. Pop ducks, but spare the goose." => chinese ? "开局拿到针的队友可以戳破黄鸭，避开白鹅。" : "The teammate carrying the needle can pop yellow ducks.",
                "Pop ducks, but spare the goose." => chinese ? "只戳黄鸭，别伤到白鹅。" : "Only pop yellow ducks. Leave the white goose intact.",
                "Someone mixed one piece of hay into a pile of needles. Find it." => chinese ? "在针堆里找出那根草，把它拾起来。" : "Search the needles for a single piece of hay and pick it up.",
                "Needles hurt when you touch them. Watch where you step." => chinese ? "碰到针会受伤，先清出一条路再往里走。" : "Touching needles hurts. Clear a path before moving in.",
                "Use tools to clear a path through the pile." => chinese ? "用工具移开挡路的针。" : "Use a tool to move needles out of your way.",
                "Keep an eye on your friends and revive anyone who goes down." => chinese ? "队友倒地时，先把对方救起来。" : "If a teammate collapses, revive them before you move on.",
                "Find the one piece of sugar hiding among all this salt." => chinese ? "拨开盐堆，找出藏在里面的糖块。" : "Search the salt pile for the lump of sugar.",
                "Pick up pieces or buy tools to clear larger areas." => chinese ? "先用手捡盐块，买到工具后就能成片清理。" : "Lift pieces by hand. Switch to tools to clear a wider patch.",
                "Split the work with your friends and keep searching." => chinese ? "和队友分区找，少翻重复的地方。" : "Give each teammate a different patch to search.",
                "Keep rare pieces for the claw machine. They pay for a turn." => chinese ? "留好稀有碎块，可以用来玩抓娃娃机。" : "Save rare pieces to play the claw machine.",
                "Pay the quota to the giant gnome at sunset." => chinese ? "日落时，把当天的配额交给巨型地精。" : "At sunset, take the quota payment to the giant gnome.",
                "Dig out the needle in your own haystack before anyone else." => chinese ? "找到自己的草堆，动手挖出里面的针。" : "Start at your own haystack and dig for your needle.",
                "You can only dig your own pile. Keep an eye on your equipment!" => chinese ? "每人只能挖自己的草堆，把工具放在手边。" : "Digging is limited to your pile. Keep your tools close.",
                "Earn money and buy tools to get ahead." => chinese ? "把赚到的钱用来买工具，加快挖掘。" : "Use your earnings to buy faster digging tools.",
                "The first player to pick up their own needle wins." => chinese ? "第一个拾起自己那根针的人获胜。" : "Pick up your needle first to win the race.",
                "Search the smaller haystacks for needles." => chinese ? "逐个翻找小草堆，把找到的针送到收藏板。" : "Search the small haystacks and take your finds to the needle board.",
                "Find needles and bring them to the collection board." => chinese ? "在草堆里找到针，再把它送到针收藏板。" : "Find a needle, then carry it to the needle board.",
                "Reset the haystack whenever you want a fresh search." => chinese ? "想重新找一轮时，重置草堆即可。" : "Reset the pile when you want to search again.",
                "No quotas. If you get knocked out, you'll get back up." => chinese ? "可以慢慢找。倒地后会自行起身。" : "Search at your own pace. You get back up after a knockout.",
                "Find the special hay and bring it to the hay board." => chinese ? "在针堆里找特殊草样，把找到的草样送到草样收藏板。" : "Carry each special piece of hay you find to the hay board.",
                "Needles hurt when you touch them. Better gloves soften the pricks." => chinese ? "换上更好的手套，减少针扎造成的伤害。" : "Wear upgraded gloves to take less damage from needles.",
                "Feed needles to the pigs (it hurts them) or sell them at a shredder." => chinese ? "把清出的针送到粉碎机换钱。拿针喂猪会伤到猪。" : "Sell loose needles at the shredder. Feeding them to pigs hurts the pigs.",
                _ => GameLocalization.Text(key)
            };
        }
		public static string[] SourceStepsForCrew(SearchPileMode mode, bool solo)
		{
			List<string> list = new List<string>(SourceSteps(mode));
			if (solo)
			{
				if (mode == SearchPileMode.GooseInDucks)
				{
					list[3] = "Pop ducks, but spare the goose.";
				}
				else
				{
					list.RemoveAt((mode == SearchPileMode.SugarInSalt) ? 2 : 3);
				}
			}
			if (DailyQuotaPolicy.Enabled)
			{
				list.Add("Pay the quota to the giant gnome at sunset.");
			}
			return list.ToArray();
		}

		public static string[] SourceStepsForSession(SearchPileMode pileMode, bool solo, int gameMode)
		{
			            if ((solo || global::RecoveryIsolation.Enabled) && gameMode != 2 && pileMode == SearchPileMode.NeedleInHay && !NeedleStackLook.Active)
            {
                bool freePlay = gameMode == 1 || gameMode == 3;
                return new[]
                {
                    freePlay ? "Find needles and take them to the collection board." : "Dig by hand and pick up any needles you uncover.",
                    "Sell hay, then buy better tools and machines at the market.",
                    freePlay ? "Reset the pile when you want to search again." : "Follow the Milestone at the top. Continue resumes your saved run.",
                    "LIVE Studio gifts can clear hay, refill the pile, or disrupt your dig."
                };
            }
			if (NeedleStackLook.Active && gameMode != 2)
			{
				return NeedleStackSteps(solo, gameMode == 1 || gameMode == 3);
			}
			switch (gameMode)
			{
			case 2:
				return new string[4] { "Dig out the needle in your own haystack before anyone else.", "You can only dig your own pile. Keep an eye on your equipment!", "Earn money and buy tools to get ahead.", "The first player to pick up their own needle wins." };
			case 1:
			case 3:
				return new string[4]
				{
					(gameMode == 3) ? "Search the smaller haystacks for needles." : "Find needles and bring them to the collection board.",
					"Pull out hay. Feed it to the pigs to earn your first dollars.",
					"Reset the haystack whenever you want a fresh search.",
					"No quotas. If you get knocked out, you'll get back up."
				};
			default:
				return SourceStepsForCrew(pileMode, solo);
			}
		}

		public static string[] NeedleStackSteps(bool solo, bool freePlay)
		{
			List<string> list = new List<string>
			{
				freePlay ? "Find the special hay and bring it to the hay board." : "Someone mixed one piece of hay into a pile of needles. Find it.",
				"Needles hurt when you touch them. Better gloves soften the pricks.",
				"Feed needles to the pigs (it hurts them) or sell them at a shredder.",
				freePlay ? "No quotas. If you get knocked out, you'll get back up." : "Keep an eye on your friends and revive anyone who goes down."
			};
			if (solo && !freePlay)
			{
				list.RemoveAt(3);
			}
			if (!freePlay && DailyQuotaPolicy.Enabled)
			{
				list.Add("Pay the quota to the giant gnome at sunset.");
			}
			return list.ToArray();
		}

		private TextMeshPro Label(string label, float x, float y, float width, float height, float size)
		{
			GameObject obj = new GameObject(label, typeof(RectTransform));
			obj.layer = base.gameObject.layer;
			obj.transform.SetParent(print.transform, worldPositionStays: false);
			TextMeshPro textMeshPro = obj.AddComponent<TextMeshPro>();
			textMeshPro.rectTransform.pivot = new Vector2(0f, 1f);
			textMeshPro.rectTransform.anchoredPosition = new Vector2(x, 0f - y);
			textMeshPro.rectTransform.sizeDelta = new Vector2(width, height);
			textMeshPro.fontSize = size * 10f;
			textMeshPro.enableAutoSizing = true;
			textMeshPro.fontSizeMin = size * 7.5f;
			textMeshPro.fontSizeMax = size * 10f;
			textMeshPro.color = new Color32(47, 40, 29, byte.MaxValue);
			textMeshPro.alignment = TextAlignmentOptions.TopLeft;
			textMeshPro.textWrappingMode = TextWrappingModes.Normal;
			textMeshPro.overflowMode = TextOverflowModes.Truncate;
			GameLocalization.KeepOriginal(textMeshPro);
			return textMeshPro;
		}

		public static string[] SourceSteps(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => new string[4] { "Find the one white goose hiding among the yellow ducks.", "Drop ducks into the lake to earn your first dollars.", "Buy a shredder and tools at the market to clear the pile.", "One teammate starts with a needle. Pop ducks, but spare the goose." }, 
				SearchPileMode.HayInNeedles => new string[4] { "Someone mixed one piece of hay into a pile of needles. Find it.", "Needles hurt when you touch them. Watch where you step.", "Use tools to clear a path through the pile.", "Keep an eye on your friends and revive anyone who goes down." }, 
				SearchPileMode.SugarInSalt => new string[4] { "Find the one piece of sugar hiding among all this salt.", "Pick up pieces or buy tools to clear larger areas.", "Split the work with your friends and keep searching.", "Keep rare pieces for the claw machine. They pay for a turn." }, 
				_ => new string[4] { "Find one tiny needle in this enormous pile of hay.", "Pull out hay. Feed it to the pigs to earn your first dollars.", "Buy tools and a shredder at the market to clear bigger chunks.", "Help your friends. If someone goes down, revive them." }, 
			};
		}
	}
}

