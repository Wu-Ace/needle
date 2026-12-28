using System;
using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Newtonsoft.Json.Linq;
using UnityEngine;

internal sealed class RecoveryAudienceEvents
{
    private readonly struct Effect
    {
        internal readonly string Name;
        internal readonly int Price;
        internal readonly double Weight;

        internal Effect(string name, int price, double visual = 1)
        {
            Name = name;
            Price = price;
            Weight = visual * (price >= 100 && price <= 500 ? 1.9 : 1) / Math.Pow(price + 20, 1.2);
        }
    }

    private static readonly Effect[] Pool =
    {
        new Effect("StrawSahur", 1, .35), new Effect("HotPotato", 10, 1.25),
        new Effect("HayCourier", 1), new Effect("BeeSwarm", 20, 1.25),
        new Effect("HayBlower", 30), new Effect("HayVacuum", 30),
        new Effect("Yeet", 100, 1.25), new Effect("HayRover", 100), new Effect("Jail", 199),
        new Effect("Airdrop", 299, 1.25), new Effect("HarvestFlamethrower", 299, 1.25),
        new Effect("TralaleroTralala", 399, 1.25), new Effect("StreamerClones", 399),
        new Effect("HayRain", 500, 1.25), new Effect("HayEngraving", 500),
        new Effect("Tornado", 1000), new Effect("StrawAscension", 1000), new Effect("Airstrike", 3000)
    };

    private sealed class Reward
    {
        internal string Id, Name, Sender, Avatar, Neighbour;
        internal int Likes;
        internal bool Comment, Featured;
        internal float RevealAt; internal long Remaining = 1;
    }

    internal const string CommentKeyword = "more";
    internal static bool IsCommentCommand(string instruction) =>
        string.Equals(instruction, "AudienceComment", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(instruction, CommentKeyword, StringComparison.OrdinalIgnoreCase);

    private const int WinnerSlot = 12;
    private const float TileStep = 100f;
    private static float ReelSeconds(bool featured) => featured ? 5.1f : 4.4f;

    private static string AdjacentEffect(Reward reward)
    {
        int index = Array.FindIndex(Pool, effect => effect.Name == reward.Name);
        int price = Pool[index].Price;
        if (reward.Featured)
            return price == 3000 ? "StrawAscension" : "Airstrike";
        return price < 100 ? "Yeet" : "HotPotato";
    }

    private readonly Queue<Reward> pending = new Queue<Reward>();
    private Reward pendingLike;
    private int likes, comments, draws;
    private string session;
    private string lastResult;
    private float resultUntil;
    private GUIStyle label, title;
    private Font regularHudFont;
    private string drawLocale;
    private int drawGoal;
    private Font drawFont;
    private readonly WrappedCopy ruleCopy = new WrappedCopy(), actionCopy = new WrappedCopy(), toastCopy = new WrappedCopy();

    private sealed class WrappedCopy
    {
        private GUIStyle style;
        private GUIContent content;
        private float width;
        internal float Height { get; private set; }

        internal void Layout(GUIStyle basis, string value, string locale, float lineWidth, float minHeight, int size, Color color, bool centered = false)
        {
            width = lineWidth;
            bool rtl = locale == "ar" || locale == "he";
            style = new GUIStyle(basis) { wordWrap = true, fontSize = size,
                alignment = centered ? TextAnchor.MiddleCenter : rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft };
            style.normal.textColor = color;
            string Display(string raw) => GameLocalizationSupplement.ForDisplay(raw, locale).Replace("\u200E", string.Empty);
            content = new GUIContent(Display(value));
            while (style.fontSize > size - 2 && style.CalcSize(content).x > width - 4) style.fontSize--;
            if (rtl && style.CalcSize(content).x > width - 4)
            {
                // Break in reading order before shaping each line for the legacy HUD.
                var lines = new List<string>();
                string line = "";
                foreach (string word in value.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && style.CalcSize(new GUIContent(Display(next))).x > width - 4)
                    {
                        lines.Add(Display(line));
                        line = word;
                    }
                    else line = next;
                }
                lines.Add(Display(line));
                content.text = string.Join("\n", lines);
            }
            Height = Mathf.Max(minHeight, Mathf.Ceil(style.CalcHeight(content, width - 4)) + 2);
        }

        internal void Draw(float x, float y) => GUI.Label(new Rect(x, y, width, Height), content, style);
    }
    private string resultEffect;
    private bool resultFeatured, resultComment;
    private readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

    private Texture2D Icon(string name, bool giftGuide = false)
    {
        string cacheKey = giftGuide ? "guide/" + name : name;
        if (icons.TryGetValue(cacheKey, out var icon)) return icon;
        string path = giftGuide ? Path.Combine(Application.streamingAssetsPath, "LiveGiftIcons", name + ".png") : Path.Combine(Path.GetDirectoryName(Application.dataPath), "ReplacementPayload", "AudienceIcons", name + ".png");
        if (File.Exists(path))
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                var loaded = new Texture2D(2, 2);
                if (ImageConversion.LoadImage(loaded, data, true)) icon = loaded;
                else UnityEngine.Object.Destroy(loaded);
            }
            catch (IOException) { }
        }
        icons[cacheKey] = icon;
        return icon;
    }

    internal bool Receive(string play, string id, string instruction, int count, string comment, string sender, string avatar)
    {
        if (session != play)
        {
            session = play;
            pending.Clear();
            pendingLike = null;
            likes = comments = draws = 0;
            lastResult = null;
            resultUntil = 0;
        }
        if (instruction.Equals("AudienceLike", StringComparison.OrdinalIgnoreCase))
        {
            var director = HaystackDirector.ActiveLocalDirector;
            if (!director || !director.ClearingFarm || count < 1) return false;
            // Likes are fungible: keep a single queued like reward instead of one per like.
            if (pendingLike == null)
            {
                pendingLike = new Reward();
                pending.Enqueue(pendingLike);
            }
            pendingLike.Likes += count;
            return true;

        }

        if (!IsCommentCommand(instruction) || count < 1) return false;
        return true; // Comment rewards retired.
    }

    private static string Draw(bool featured)
    {
        double total = 0;
        foreach (Effect effect in Pool)
            total += featured ? (effect.Price >= 1000 ? 1.0 / effect.Price : 0) : effect.Weight;
        double choice = UnityEngine.Random.value * total;
        foreach (Effect effect in Pool)
        {
            double weight = featured ? (effect.Price >= 1000 ? 1.0 / effect.Price : 0) : effect.Weight;
            if (weight == 0) continue;
            choice -= weight;
            if (choice <= 0) return effect.Name;
        }
        return Pool[Pool.Length - 1].Name;
    }

    internal void Dispatch(RecoveryGiftPanel panel, Func<string, bool> ready)
    {
        if (pending.Count == 0) return;
        Reward reward = pending.Peek();
        if (Time.time < resultUntil) return;
        if (!ready(reward.Name)) return;
        if (reward.Likes > 0) {
            if (HaystackDirector.ActiveLocalDirector.AddEquipmentLikes(reward.Likes)) {
                if (ReferenceEquals(reward, pendingLike)) pendingLike = null;
                pending.Dequeue();
            }
            return;
        }
        if (!reward.Comment && reward.RevealAt == 0)
        {
            reward.Neighbour = AdjacentEffect(reward);
            reward.RevealAt = Time.time + ReelSeconds(reward.Featured);
            return;
        }
        if (Time.time < reward.RevealAt) return;
        var payload = new JObject
        {
            ["event_id"] = reward.Id,
            ["count"] = 1,
            ["sender"] = new JObject
            {
                ["id"] = reward.Comment ? null : "audience-likes",
                ["name"] = reward.Comment ? reward.Sender : "LIVE Likes",
                ["avatar_url"] = reward.Avatar
            }
        };
        bool accepted = panel.QueueCopies(reward.Name, payload.ToString(Newtonsoft.Json.Formatting.None), 1, true);
        if (!accepted) { resultUntil = Time.time + 1f; return; }
        if (reward.Comment && accepted && --reward.Remaining > 0) reward.Id = "audience-comment:" + Guid.NewGuid().ToString("N"); else pending.Dequeue();
        if (accepted && reward.Comment) return;
        resultEffect = accepted ? reward.Name : null;
        resultFeatured = reward.Featured;
        resultComment = false;
        lastResult = accepted
            ? (reward.Comment ? "Hay Courier summoned" : RecoveryGiftCatalog.CommandName(reward.Name) ?? reward.Name)
            : "Effect unavailable";
        resultUntil = Time.time + 2f;
    }

    internal void ReportCourier(string eventId, bool started)
    {
        if (eventId == null || !eventId.StartsWith("audience-comment:", StringComparison.Ordinal)) return;
        resultEffect = started ? "HayCourier" : null;
        resultFeatured = false;
        resultComment = true;
        lastResult = started ? Local("Hay Courier summoned", "送草小人已出发", "送草小人已出發", "تم استدعاء ناقل القش", "שליח החציר הוזעק") : Local("Effect unavailable", "效果暂不可用", "效果暫不可用", "التأثير غير متاح", "האפקט אינו זמין");
        resultUntil = Time.time + 2f;
    }

    internal static string Local(string english, string simplified, string traditional, string arabic, string hebrew)
    {
        return GameLocalization.CurrentCode switch
        {
            "zh-Hans" => simplified,
            "zh-Hant" => traditional,
            "ar" => arabic,
            "he" => hebrew,
            _ => GameLocalization.Text(english)
        };
    }

    private static readonly Color Back = CleanHudArtwork.Cream;
    private static readonly Color Track = CleanHudArtwork.Track;
    private static readonly Color Ink = CleanHudArtwork.GrassInk;
    private static readonly Color Muted = new Color32(48, 94, 32, 255);
    private static readonly Color Pink = new Color32(196, 80, 43, 255);
    private static readonly Color Mint = CleanHudArtwork.Grass;
    private static readonly Color Gold = new Color32(170, 102, 12, 255);

    internal static float HudScale => Mathf.Clamp(Mathf.Min(Screen.height / 1080f, Screen.width / 1500f), .55f, 2f);
    internal static float HudCardScale => HudScale * 1.22f;

    private HaystackDirector wheelNoticeDirector;
    private bool wheelNoticeWasVisible;
    private float wheelNoticeStartedAt = float.NegativeInfinity;
    private GUIStyle wheelHeadingStyle;
    private GUIStyle wheelMessageStyle;

    internal void DrawHud(RecoveryViewerGifts viewers)
    {
        if (NeedleInAHaystack.ProductionCanvasHud.CoveringFarm || HaystackDirector.ActiveLocalDirector?.IsFarmOpeningPlaying == true) return;
        if (Event.current.type != EventType.Repaint) return;
        if (label == null)
        {
            regularHudFont = GameUiTypography.SourceFont;
            label = new GUIStyle(GUI.skin.label) { font = regularHudFont, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            title = new GUIStyle(label) { fontStyle = FontStyle.Bold };
        }
        regularHudFont = GameUiTypography.SourceFont ?? GUI.skin.label.font;
        label.font = title.font = FarmHudCopy.FontForLocale(regularHudFont);
        var previous = GUI.matrix;
        var director = HaystackDirector.ActiveLocalDirector;
        if (!RecoveryGiftPanel.SideHudHidden)
            DrawAudienceCards(viewers, director);
        DrawRewardNotices(director);
        bool zh=GameLocalization.CurrentCode.StartsWith("zh");
        float resultY = Screen.height * .17f;
        if (director && Time.time < director.DrawNoticeUntil)
        {
            const float width = 340f;
            float zoom = Mathf.Min(HudCardScale, (Screen.width - 16f) / width);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * zoom) * .5f,
                resultY), Quaternion.identity, new Vector3(zoom, zoom, 1f));
            Color original = GUI.color;
            float alpha = Mathf.Clamp01((director.DrawNoticeUntil - Time.time) / .25f);
            GUI.color = original * new Color(1f, 1f, 1f, alpha);
            Rounded(new Rect(0, 0, width, 48), Back, 12);
            var icon = RecoveryMarketFixtures.PrizeIcon(director.LatestDraw);
            if (icon) GUI.DrawTexture(new Rect(8, 4, 40, 40), icon, ScaleMode.ScaleToFit);
            TextAt(56, 0, width - 64, 48, RecoveryDrawPrize.Title(director.LatestDraw, zh), Ink, 25, true);
            GUI.color = original;
        }
        GUI.matrix = previous;
    }

    private const string GiftGuidePreference = "Needle.ShowGiftGuide";

    internal static bool GiftGuideVisible
    {
        get => PlayerPrefs.GetInt(GiftGuidePreference, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(GiftGuidePreference, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    private const string EngagementProgressPreference = "Needle.ShowEngagementProgress";

    internal static bool EngagementProgressVisible
    {
        get => PlayerPrefs.GetInt(EngagementProgressPreference, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(EngagementProgressPreference, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    internal void DrawAudienceCards(RecoveryViewerGifts viewers, HaystackDirector director, string film = null)
    {
        float scale = HudScale;
        var cardLayout = Matrix4x4.TRS(new Vector3(24 * scale, 110 * scale), Quaternion.identity, new Vector3(HudCardScale, HudCardScale, 1));
        GUI.matrix = cardLayout;

        const float guideTop = -10f;
        const float guideHeight = 260f;
        if (film == null && GiftGuideVisible)
        {
            Rounded(new Rect(0, -76, 396, 57), new Color(.13f,.09f,.05f,.96f), 9);
            DrawBouncingTitle();
            GUI.matrix = cardLayout;
            DrawGiftGuide(guideTop, guideHeight);
        }
        GUI.matrix = cardLayout;
        // The existing engagement cards start at local y=-40.
        GUI.matrix *= Matrix4x4.Translate(new Vector3(0, guideTop + guideHeight + 8f + 40f, 0));
        if (film == null && EngagementProgressVisible)
        {
            int target = HaystackDirector.ChestLikeGoal;
            int earned = director ? director.ChestLikeProgress : 0;
            Panel(-40, 0, 76, Pink);
            string titleText = Local("Like Chest", "点赞宝箱", "點讚寶箱", "صندوق الإعجابات", "תיבת לייקים");
            TextAt(15,-37,190,28,titleText,Ink,23,true);
            TextAt(194,-37,116,28,$"{earned} / {target}",Ink,23,true,true);
            Progress(15,-5,295,(float)earned/target,Pink);
            TextAt(15,5,295,24,Local("A chest drops every 300 likes", "每满300赞空降一个宝箱", "每滿300讚空降一個寶箱", "يسقط صندوق كل 300 إعجابًا", "תיבה נוחתת בכל 300 לייקים"),Muted,17);
        }
        GUI.matrix *= Matrix4x4.Translate(new Vector3(0, -34, 0));


        Reward next = pending.Count > 0 ? pending.Peek() : null;
        bool revealing = next != null && Time.time < next.RevealAt;
        if (film == null && revealing) DrawReel(next);
        else if (film == null && Time.time < resultUntil && lastResult != null) DrawResult();
        else if (film == null && next != null)
        {
            Panel(164, 0, 39, next.Comment ? Mint : next.Featured ? Gold : Pink);
            TextAt(15, 164, 295, 39, string.Format(Local("Waiting to trigger · {0}", "已达标，等待触发 · {0}", "已達標，等待觸發 · {0}", "بانتظار التنفيذ · {0}", "ממתין להפעלה · {0}"), pending.Count), Ink, 18, true);
        }


        if (viewers)
        {
            float senderY = revealing ? 280 : Time.time < resultUntil && lastResult != null ? 258 : next != null ? 211 : 164;
            viewers.DrawCommentSenders(senderY,film);
        }
    }

    private void DrawRewardNotices(HaystackDirector director)
    {
        if (wheelNoticeDirector != director)
        {
            wheelNoticeDirector = director;
            wheelNoticeWasVisible = false;
            wheelNoticeStartedAt = float.NegativeInfinity;
        }
        bool visible = director && !director.IsVictory && director.ShowWheelDashNotice;
        float now = Time.time;
        if (visible && !wheelNoticeWasVisible) wheelNoticeStartedAt = now;
        wheelNoticeWasVisible = visible;

        float elapsed = now - wheelNoticeStartedAt;
        float y = Screen.height * .29f;
        if (visible) y += DrawRewardNotice(director.WheelNoticeText(), elapsed, y) + 12f;
        if (director && !director.IsVictory && director.ShowChestNotice)
        {
            int likes = HaystackDirector.ChestLikeGoal;
            string text = Local($"{likes} likes unlocked a chest!", $"点赞满 {likes}，宝箱已出现！", $"點讚滿 {likes}，寶箱已出現！", $"ظهر صندوق بعد {likes} إعجابًا!", $"תיבה הופיעה אחרי {likes} לייקים!");
            DrawRewardNotice(text, director.ChestNoticeElapsed, y);
        }
    }

    private float DrawRewardNotice(string text, float elapsed, float screenY)
    {

        var plum = new Color32(80, 27, 71, 255);
        var violet = new Color32(105, 40, 151, 255);
        var pink = new Color32(255, 102, 165, 255);
        var aqua = new Color32(72, 225, 216, 255);
        var gold = new Color32(255, 198, 70, 255);
        var cream = new Color32(255, 249, 223, 255);
        wheelHeadingStyle ??= new GUIStyle(title) { fontSize = 34, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        wheelMessageStyle ??= new GUIStyle(title) { fontSize = 23, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        wheelHeadingStyle.font = wheelMessageStyle.font = title.font;
        wheelHeadingStyle.normal.textColor = cream;
        wheelMessageStyle.normal.textColor = plum;
        string locale = GameLocalization.CurrentCode;
        var heading = new GUIContent(GameLocalizationSupplement.ForDisplay(
            Local("Congratulations!", "恭喜！", "恭喜！", "تهانينا!", "מזל טוב!"), locale));
        var message = new GUIContent(GameLocalizationSupplement.ForDisplay(
            text, locale));
        float scale = Mathf.Min(HudCardScale, Screen.width / 264f);
        float width = Mathf.Min((Screen.width - 24f) / scale, Mathf.Max(240f,
            Mathf.Ceil(wheelHeadingStyle.CalcSize(heading).x) + 76f,
            Mathf.Ceil(wheelMessageStyle.CalcSize(message).x) + 60f));
        float headingHeight = Mathf.Max(49f, Mathf.Ceil(wheelHeadingStyle.CalcHeight(heading, width - 76f)) + 8f);
        float messageHeight = Mathf.Max(42f, Mathf.Ceil(wheelMessageStyle.CalcHeight(message, width - 60f)) + 12f);
        float messageTop = 10f + headingHeight;
        float height = messageTop + messageHeight + 11f;
        float entrance = Mathf.SmoothStep(0f, 1f, elapsed / .22f);
        float alpha = entrance;
        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - width * scale) * .5f, screenY - 20f * (1f - entrance)),
            Quaternion.identity, new Vector3(scale, scale, 1f));
        GUI.color = previousColor * new Color(1f, 1f, 1f, alpha);

        Rounded(new Rect(0, 5, width, height), plum, 18);
        Rounded(new Rect(0, 0, width, height), gold, 18);
        Rounded(new Rect(4, 4, width - 8, height - 8), violet, 15);
        Rounded(new Rect(14, messageTop, width - 28, messageHeight), cream, 10);
        float accentY = messageTop + (messageHeight - 22f) * .5f;
        Rounded(new Rect(18, accentY, 4, 22), pink, 2);
        Rounded(new Rect(width - 22, accentY, 4, 22), aqua, 2);
        for (int bulb = 0; bulb < 4; bulb++)
        {
            float y = 15f + bulb * 10f;
            int phase = (bulb + (int)(elapsed * 6f)) % 3;
            Color light = phase == 0 ? aqua : phase == 1 ? pink : gold;
            Rounded(new Rect(16, y, 6, 6), light, 3);
            Rounded(new Rect(width - 22, y, 6, 6), light, 3);
        }
        GUI.Label(new Rect(38, 7, width - 76, headingHeight), heading, wheelHeadingStyle);
        GUI.Label(new Rect(30, messageTop, width - 60, messageHeight), message, wheelMessageStyle);
        GUI.color = previousColor;
        GUI.matrix = previousMatrix;
        return (height + 5f) * scale;
    }

    private void DrawReel(Reward next)
    {
        Color accent = next.Featured ? Gold : Pink;
        Panel(164, 0, 108, accent);
        TextAt(15, 169, 295, 28, next.Featured ? Local("High-tier draw", "高阶抽奖", "高階抽獎", "سحب الجوائز الكبرى", "הגרלת פרסים גדולים") :
            Local("Drawing…", "正在抽奖…", "正在抽獎…", "جارٍ السحب…", "ההגרלה בעיצומה…"), accent, 20, true);
        float seconds = ReelSeconds(next.Featured);
        float elapsed = Mathf.Clamp(seconds - (next.RevealAt - Time.time), 0f, seconds);
        float approach = seconds - 1.25f;
        float tension = Mathf.Clamp01((elapsed - approach) / 1.25f);
        float travel = ReelTravel(elapsed, seconds);
        int first = Mathf.FloorToInt(travel / TileStep) - 1;
        float pointer = 147.5f + Mathf.Clamp((WinnerSlot * TileStep - travel) * .4f, 0f, 2f) * tension;

        GUI.BeginGroup(new Rect(15, 200, 295, 58));
        for (int i = first; i <= first + 4; i++)
        {
            string name = i == WinnerSlot ? next.Name : i == WinnerSlot + 1 ? next.Neighbour :
                next.Featured ? Pool[Pool.Length - 1 - (Mathf.Abs(i) % 3)].Name : Pool[Mathf.Abs(i) % Pool.Length].Name;
            float x = 147.5f + i * TileStep - travel - 45f;
            float proximity = 1f - Mathf.Clamp01(Mathf.Abs(x + 45f - pointer) / 175f);
            Rounded(new Rect(x, 1, 90, 55), Track, 7);
            var icon = Icon(name);
            if (icon) GUI.DrawTexture(new Rect(x + 15, 3, 60, 51), icon, ScaleMode.ScaleToFit);
            Fill(new Rect(x, 0, 90, 58), new Color(0, 0, 0, .67f * tension * (1f - proximity)));
        }
        GUI.EndGroup();
        float needle = 15 + pointer;
        Fill(new Rect(needle - 1.5f, 198, 3, 62), new Color(accent.r, accent.g, accent.b, .52f));
        for (int i = 0; i < 6; i++)
            Fill(new Rect(needle - (6 - i), 198 + i, (6 - i) * 2, 1), accent);
    }

    internal static float ReelTravel(float elapsed, float seconds)
    {
        float winner = WinnerSlot * TileStep;
        float approach = seconds - 1.25f;
        // Ease toward the next prize just long enough for the boundary to pass the pointer.
        if (elapsed <= approach)
        {
            float remaining = 1f - Mathf.Clamp01(elapsed / approach);
            return (winner + TileStep * .52f) * (1f - remaining * remaining * remaining);
        }

        // One return stroke and a small recoil, followed by a visible stop on the winner.
        float returnTime = elapsed - approach;
        if (returnTime < .68f)
            return winner + Mathf.SmoothStep(TileStep * .52f, -4f, returnTime / .68f);
        return winner + Mathf.SmoothStep(-4f, 0f, Mathf.Clamp01((returnTime - .68f) / .27f));
    }

    private void DrawResult()
    {
        Color accent = resultComment ? Mint : resultFeatured ? Gold : Pink;
        Panel(164, 0, 86, accent);
        Texture2D texture = resultEffect != null ? Icon(resultEffect) : null;
        if (texture)
        {
            Fill(new Rect(15, 176, 58, 60), Track);
            GUI.DrawTexture(new Rect(20, 179, 48, 53), texture, ScaleMode.ScaleToFit);
        }
        float x = texture ? 83 : 15;
        string kind = resultComment ? Local("Comment reward", "评论奖励", "留言獎勵", "مكافأة التعليق", "פרס על תגובה") :
            resultFeatured ? Local("High-tier result", "高阶抽中", "高階抽中", "نتيجة سحب الجوائز الكبرى", "תוצאת הגרלת הפרסים הגדולים") : Local("Like draw result", "点赞抽中", "點讚抽中", "نتيجة سحب الإعجابات", "תוצאת הגרלת הלייקים");
        TextAt(x, 173, 310 - x, 23, kind, Ink, 16, true);
        TextAt(x, 195, 310 - x, 41, resultEffect != null && !resultComment ? RecoveryGiftCatalog.LocalizedName(resultEffect) ?? lastResult : lastResult, Ink, 23, true);
    }

    private static readonly (string key, int coins)[] HelpGifts = {
        ("RapidSweep", 10),
        ("HayVacuum", 30),
        ("HayRover", 100),
        ("HarvestFlamethrower", 299),
        ("StreamerClones", 399),
        ("HayEngraving", 500),
    };
    private static readonly (string key, int coins)[] HonorGifts = {
        ("StrawAscension", 1000),
    };
    private static readonly (string key, int coins)[] MischiefGifts = {
        ("StrawSahur", 1),
        ("HayCourier", 1),
        ("HotPotato", 10),
        ("BeeSwarm", 20),
        ("HayBlower", 30),
        ("Yeet", 100),
        ("Jail", 199),
        ("Airdrop", 299),
        ("TralaleroTralala", 399),
        ("HayRain", 500),
        ("Tornado", 1000),
        ("Airstrike", 3000),
    };
    internal static int UnitPrice(string key)
    {
        if (key == RecoveryMeteorLasso.GiftName) return 3000;
        if (key == "HaystackDrop") key = "StrawSahur";
        if (key == "PigParade") key = "TralaleroTralala";
        foreach (var item in HonorGifts) if (item.key == key) return item.coins;
        foreach (var item in HelpGifts) if (item.key == key) return item.coins;
        foreach (var item in MischiefGifts) if (item.key == key) return item.coins;
        return 0;
    }
    private GUIStyle bannerStyle;
    private GUIContent bannerText;
    private string bannerLocale;
    private readonly List<Vector2> letterSpans = new List<Vector2>();
    private static readonly Rect BannerLine = new Rect(14,-75,369,55);

    private void DrawBouncingTitle()
    {
        string locale = GameLocalization.CurrentCode;
        if (bannerStyle == null || bannerLocale != locale || bannerStyle.font != title.font)
        {
            bannerLocale = locale;
            bannerStyle = new GUIStyle(title) { fontSize = 37, alignment = TextAnchor.MiddleLeft };
            string copy = locale switch
            {
                "zh-Hans" => "找不到针，我就不下班！",
                "zh-Hant" => "找不到針，我就不下班！",
                "ru" => "Пока не найду иголку, с работы не уйду!",
                "es" or "es-419" => "¡Hasta que encuentre la aguja, no me voy!",
                "pt-BR" or "pt-PT" => "Só saio quando encontrar a agulha!",
                "de" => "Erst die Nadel, dann ist Feierabend!",
                "ja" => "針を見つけるまで帰らないぞ！",
                "fr" => "Pas question de rentrer sans mon aiguille !",
                "pl" => "Nie wyjdę z pracy, póki nie znajdę igły!",
                "ko" => "바늘을 찾을 때까지 퇴근은 없다!",
                "tr" => "İğneyi bulmadan mesai bitmez!",
                "uk" => "Поки не знайду голку, з роботи не піду!",
                "it" => "Finché non trovo l’ago, resto al lavoro!",
                "th" => "หาเข็มไม่เจอ ก็ไม่เลิกงาน!",
                "cs" => "Dokud nenajdu jehlu, z práce nejdu!",
                "hu" => "Amíg meg nem találom a tűt, nem megyek haza!",
                "nl" => "Ik ga pas naar huis als ik de naald heb!",
                "vi" => "Chưa tìm thấy kim thì chưa tan ca!",
                "da" => "Jeg holder først fri, når jeg har fundet nålen!",
                "no" => "Jeg tar ikke fri før jeg finner nåla!",
                "sv" => "Jag går inte hem förrän jag hittat nålen!",
                "fi" => "En lähde töistä ennen kuin löydän neulan!",
                "ro" => "Nu plec de la muncă până nu găsesc acul!",
                "bg" => "Няма да си тръгна, докато не намеря иглата!",
                "el" => "Δεν σχολάω αν δεν βρω τη βελόνα!",
                "id" => "Belum ketemu jarumnya, belum pulang!",
                "ms" => "Selagi belum jumpa jarum, aku tak balik!",
                "ar" => "لن أغادر العمل حتى أجد الإبرة!",
                "az" => "İynəni tapmadan işdən çıxmayacağam!",
                "my" => "အပ်မတွေ့မချင်း အလုပ်မဆင်းဘူး!",
                "he" => "עד שלא אמצא את המחט, לא אסיים את המשמרת!",
                "hr" => "Ne idem s posla dok ne nađem iglu!",
                _ => "I’m not clocking out till I find that needle!"
            };
            bannerText = new GUIContent(GameLocalizationSupplement.ForDisplay(copy, locale).Replace("\u200E", string.Empty));
            while (bannerStyle.fontSize > 12 && bannerStyle.CalcSize(bannerText).x > BannerLine.width) bannerStyle.fontSize--;
            letterSpans.Clear();
            var elements = System.Globalization.StringInfo.GetTextElementEnumerator(bannerText.text);
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                if (string.IsNullOrWhiteSpace(element)) continue;
                float left = bannerStyle.GetCursorPixelPosition(BannerLine, bannerText, elements.ElementIndex).x;
                float right = bannerStyle.GetCursorPixelPosition(BannerLine, bannerText, elements.ElementIndex + element.Length).x;
                letterSpans.Add(new Vector2(Mathf.Min(left,right), Mathf.Max(left,right)));
            }
            if (locale == "ar" || locale == "he") letterSpans.Sort((a,b) => b.x.CompareTo(a.x));
        }
        float step = Mathf.Min(.19f, 3f / Mathf.Max(1, letterSpans.Count));
        float position = Mathf.Repeat(Time.time, GiftPageSeconds) / step;
        int index = Mathf.FloorToInt(position);
        bannerStyle.normal.textColor = Color.white;
        if (index >= letterSpans.Count)
        {
            GUI.Label(BannerLine, bannerText, bannerStyle);
            return;
        }
        Vector2 span = letterSpans[index];
        float lift = Mathf.Sin(Mathf.PI * (position - index));
        DrawBannerSlice(BannerLine.x, span.x, 0);
        DrawBannerSlice(span.y, BannerLine.xMax, 0);
        bannerStyle.normal.textColor = Color.Lerp(Color.white, new Color(1f,.83f,.48f), lift);
        DrawBannerSlice(span.x, span.y, 7 * lift);
    }

    private void DrawBannerSlice(float left, float right, float lift)
    {
        if (right <= left) return;
        Rect clip = new Rect(left, BannerLine.y - 8, right - left, BannerLine.height + 8);
        GUI.BeginGroup(clip);
        GUI.Label(new Rect(BannerLine.x-left,8-lift,BannerLine.width,BannerLine.height),bannerText,bannerStyle);
        GUI.EndGroup();
    }
    private const float GiftPageSeconds = 6f;
    private void DrawGiftGuide(float top, float height)
    {
        const int rows = 3;
        int helpPages = (HelpGifts.Length + rows - 1) / rows;
        int mischiefPages = (MischiefGifts.Length + rows - 1) / rows;
        int turn = Mathf.FloorToInt(Time.time / GiftPageSeconds) % (helpPages + mischiefPages + 1);
        bool help = turn < helpPages;
        bool honor = turn == helpPages + mischiefPages;
        var group = honor ? HonorGifts : help ? HelpGifts : MischiefGifts;
        int page = honor ? 0 : help ? turn : turn - helpPages;
        int start = page * rows;
        int count = Mathf.Min(rows, group.Length - start);
        var accent = honor ? Gold : help ? Mint : Pink;
        Panel(top, 0, height, accent);
        string category = honor ? Local("Honor gift","荣誉礼物","榮譽禮物","هدية تكريم","מתנת כבוד") : help ? Local("Send gifts to help the player", "送礼帮助玩家", "送禮幫助玩家", "أرسل هدايا لمساعدة اللاعب", "שלחו מתנות כדי לעזור לשחקן") : Local("Send gifts to slow the player down", "送礼干扰玩家", "送禮干擾玩家", "أرسل هدايا لإبطاء اللاعب", "שלחו מתנות כדי להאט את השחקן");
        TextAt(15,top + 5,235,27,category,Ink,24,true);
        TextAt(257,top + 5,53,27,$"{page + 1}/{(honor ? 1 : help ? helpPages : mischiefPages)}",Muted,16,false,true);
        for (int i = 0; i < count; i++)
        {
            var item = group[start + i];
            float y = top + 36 + i * 73;
            var icon = Icon(item.key, true);
            if (icon) GUI.DrawTexture(new Rect(13,y,68,68),icon,ScaleMode.ScaleToFit);
            TextAt(92,y+1,221,33,RecoveryGiftCatalog.LocalizedName(item.key) ?? item.key,Ink,26,true);
            DrawPriceCoin(94, y + 39);
            TextAt(121,y+34,192,34,(honor ? item.coins + (GameLocalization.CurrentCode.StartsWith("zh") ? "  能量 +1000" : "  +1000 energy") : item.coins.ToString()),Ink,28,true);
        }
    }
    private static void DrawPriceCoin(float x, float y)
    {
        Rounded(new Rect(x, y, 23, 23), new Color32(132, 78, 15, 255), 12);
        Rounded(new Rect(x + 1, y + 1, 21, 20), new Color32(255, 213, 74, 255), 10);
        Rounded(new Rect(x + 4, y + 4, 15, 14), new Color32(219, 145, 22, 255), 7);
        Rounded(new Rect(x + 5, y + 5, 13, 12), new Color32(255, 190, 38, 255), 6);
        Rounded(new Rect(x + 8, y + 3, 7, 2), new Color32(255, 242, 166, 255), 1);
    }

    private readonly Dictionary<(string value, int size, bool bold, float width, float height), (GUIContent text, int size)> textLayouts = new();
    private string layoutLocale;
    private Font layoutFont;

    private void TextAt(float x, float y, float width, float height, string value, Color color, int size, bool bold = false, bool right = false)
    {
        GUIStyle style = bold ? title : label;
        style.fontSize = size;
        style.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        style.normal.textColor = color;
        string locale = GameLocalization.CurrentCode;
        style.font = FarmHudCopy.FontForLocale(regularHudFont);
        if (layoutLocale != locale || layoutFont != style.font)
        {
            textLayouts.Clear();
            layoutLocale = locale;
            layoutFont = style.font;
        }
        var key = (value, size, bold, width, height);
        if (!textLayouts.TryGetValue(key, out var layout))
        {
            var text = new GUIContent(GameLocalizationSupplement.ForDisplay(value, locale).Replace("\u200E", string.Empty));
            while (style.fontSize > 12)
            {
                var extent = style.CalcSize(text);
                if (extent.x <= width && (locale != "my" || extent.y <= height)) break;
                style.fontSize--;
            }
            layout = (text, style.fontSize);
            if (textLayouts.Count >= 256) textLayouts.Clear();
            textLayouts[key] = layout;
        }
        style.fontSize = layout.size;
        GUI.Label(new Rect(x, y, width, height), layout.text, style);
    }

    private static void Panel(float y, float x, float height, Color accent)
    {
        Rounded(new Rect(x, y, 325, height), Back, 10);
        Rounded(new Rect(x + 3, y + 5, 4, height - 10), accent, 2);
    }

    private static void Progress(float x, float y, float width, float fill, Color accent)
    {
        Rounded(new Rect(x, y, width, 6), Track, 3);
        if (fill > 0) Rounded(new Rect(x, y, width * fill, 6), accent, 3);
    }

    private static void Rounded(Rect rect, Color tint, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, tint, 0f, radius);
    }

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color * RecoveryStrawAscension.HudTint;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
