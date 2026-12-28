using System.Globalization;
using NeedleInAHaystack.Gameplay;
using NeedleInAHaystack;
using UnityEngine;

internal sealed class RecoveryHayCountHud : MonoBehaviour
{
    const float SampleInterval = 0.15f;
    const float AnimationDuration = .85f;

    sealed class Change
    {
        public int Side;
        public Vector2 Position;
        public bool Increase;
        public readonly GUIContent Content = new GUIContent();
        public int MeasuredSize;
        public float MeasuredWidth;
        public float Time;
    }

    readonly Change[] changes = new Change[8];
    // Visit opposite sides in turn and reuse each slot only after eight emissions.
    static readonly Vector2[] positions = {
        new Vector2(-260, 0), new Vector2(260, 88), new Vector2(0, 176), new Vector2(260, 0),
        new Vector2(-260, 176), new Vector2(0, 88), new Vector2(-260, 88), new Vector2(260, 176)
    };
    readonly GUIContent number = new GUIContent();
    readonly GUIContent title = new GUIContent();
    string titleLocale;
    float lastFloatExpiry;
    RecoveryViewerGifts gifts;
    int nextChange;
    Change latest;
    HaystackDirector director;
    long count;
    long pendingCourierHay;
    long pendingPlayerRemoval;
    long pendingPassiveRemoval;
    readonly Change passivePulse = new Change();
    float nextSample;
    string countText;
    GUIStyle label;


    static RecoveryHayCountHud visible;
    void OnDisable() { if (visible == this) visible = null; director = null; pendingCourierHay = 0; }

    internal static void RecordPlayerRemoval(HaystackDirector pile, long removed)
    {
        if (visible && visible.director == pile && removed > 0)
            visible.pendingPlayerRemoval += removed;
    }

    internal static void RecordPassiveRemoval(HaystackDirector pile, long removed)
    {
        if (visible && visible.director == pile && removed > 0)
            visible.pendingPassiveRemoval += removed;
    }

    internal static void RecordCourierDelivery(HaystackDirector pile, int added)
    {
        if (visible && visible.director == pile && added > 0)
            visible.pendingCourierHay += added;
    }
        internal static float HudPulse(out Vector2 shift)
        {
            shift = Vector2.zero;
            if (!visible || !visible.director || visible.latest == null) return 0f;
            float age = Time.unscaledTime - visible.latest.Time;
            if (age >= .21f || ProductionCanvasHud.CoveringFarm) return 0f;
            var settings = LocalPauseSettingsService.Instance?.EffectiveSettings;
            if (settings != null && (!settings.screenShake || settings.reducedMotion)) return 0f;
            float fade = 1f - age / .21f;
            float pulse = fade * fade;
            shift = new Vector2(visible.latest.Side * Mathf.Cos(age * 65f), Mathf.Sin(age * 82f) * .67f)
                * (Screen.height * .009f * pulse);
            return pulse;
        }
    internal static float NeedleRowBottom => visible && visible.director ? visible.needleRowBottom : 0f;
    float needleRowBottom;
    internal long DisplayedCount => count;
    internal string DisplayedText => countText;
    internal Rect PanelRect { get; private set; }

    void LateUpdate()
    {
        var pile = HaystackDirector.ActiveLocalDirector;
        if (!pile || !pile.IsSpawned || pile.IsPileResetting || !RecoveryGiftPanel.HasLocalPlayer())
        {
            director = null;
            pendingCourierHay = 0;
            return;
        }

        float now = Time.unscaledTime;
        if (director == pile && now < nextSample)
            return;

        nextSample = now + SampleInterval;
        long current = pile.PhysicsHay?.TotalPieces ?? pile.RemainingPileHay;
        if (director != pile)
        {
            var localPlayer = Unity.Netcode.NetworkManager.Singleton?.LocalClient?.PlayerObject;
            if (localPlayer && localPlayer.TryGetComponent(out PhysicsPlayerController controller) &&
                localPlayer.TryGetComponent(out PlayerVitals health))
                RecoveryYeetCannon.Tracker(controller, health);
            visible = this;
            director = pile;
            System.Array.Clear(changes, 0, changes.Length);
            nextChange = 0;
            latest = null;
            pendingPlayerRemoval = 0;
            pendingPassiveRemoval = 0;
            pendingCourierHay = 0;
        }
        else
        {
            long courierHay = pendingCourierHay;
            pendingCourierHay = 0;
            long passive = pendingPassiveRemoval;
            pendingPassiveRemoval = 0;
            if (passive > 0)
            {
                passivePulse.Increase = false;
                passivePulse.Side = 1;
                passivePulse.Time = now;
                latest = passivePulse;
            }
            long otherGain = current - count - courierHay + passive;
            if (otherGain > 0) QueueChange(otherGain, now);
            QueueChange(-pendingPlayerRemoval, now);
            pendingPlayerRemoval = 0;
            QueueChange(courierHay, now);
            if (current == count) return;
        }

        count = current;
        number.text = count.ToString("N0", CultureInfo.InvariantCulture);
        countText = "Hay  " + number.text;
    }

    void QueueChange(long delta, float now)
    {
        if (delta == 0) return;
        var change = changes[nextChange] ??= new Change();
        change.Side = nextChange % 2 == 0 ? -1 : 1;
        change.Position = positions[nextChange];
        nextChange = (nextChange + 1) % changes.Length;
        change.Increase = delta > 0;
        latest = change;
        lastFloatExpiry = now + AnimationDuration;
        change.MeasuredSize = 0;
        change.Content.text = delta.ToString("+#,0;-#,0", CultureInfo.InvariantCulture);
        change.Time = now;
    }

    void OnGUI()
    {
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (NeedleInAHaystack.ProductionCanvasHud.CoveringFarm || HaystackDirector.ActiveLocalDirector?.IsFarmOpeningPlaying == true) return;
        if (!director || Event.current.type != EventType.Repaint)
            return;

        label ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            fontStyle = FontStyle.Bold
        };

        Rect safe = Screen.safeArea;
        float scale = Mathf.Min(safe.height / 900f, safe.width / 1280f);
        float center = safe.center.x;
        float top = Screen.height - safe.yMax + 12 * scale;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(58 * scale));
        float width = Mathf.Max(270 * scale, label.CalcSize(number).x + 32 * scale);
        var panel = new Rect(center - width / 2, top, width, 108 * scale);
        PanelRect = panel;
        Color previous = GUI.color;
        GUI.color = RecoveryStrawAscension.HudTint;
        var corners = Vector4.one * 19 * scale;
        GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, RecoveryStrawAscension.HudTint * new Color32(231,170,62,255), Vector4.zero, corners);
        float inset = 3 * scale;
        var inner = new Rect(panel.x + inset, top + inset, width - 2 * inset, panel.height - 2 * inset);
        GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, RecoveryStrawAscension.HudTint * new Color32(57,32,15,252), Vector4.zero, corners - Vector4.one * inset);
        var amount = new Rect(panel.x, top + 33 * scale, width, 69 * scale);
        var matrix = GUI.matrix;
        bool reduced = LocalPauseSettingsService.Instance?.EffectiveSettings?.reducedMotion == true;
        float t = latest == null ? 1f : Mathf.Clamp01((Time.unscaledTime - latest.Time) / .32f);
        float kick = Mathf.Sin(Mathf.PI * Mathf.Pow(t, .65f)) * (1f - t);
        if (!reduced && latest != null) {
            amount.x += latest.Side * Mathf.Sin(t * Mathf.PI * 2f) * (1f-t) * 15f * scale;
            amount.y -= kick * 9f * scale;
            GUIUtility.ScaleAroundPivot(Vector2.one * (1f + kick * .27f), amount.center);
        }
        label.normal.textColor = Color.Lerp(new Color32(255,196,63,255), latest != null && latest.Increase ? Gain : Loss, 1f-t);
        GUI.Label(amount, number, label);
        GUI.matrix = matrix;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(24 * scale));
        label.normal.textColor = new Color32(255,244,216,255);
        if (titleLocale != GameLocalization.CurrentCode)
        {
            titleLocale = GameLocalization.CurrentCode;
            string localized = FarmHudCopy.Label(FarmHudCopy.Field.HayLeft).ToUpper(GameLocalization.Culture);
            title.text = GameLocalizationSupplement.ForDisplay(localized, titleLocale);
        }
        label.font = FarmHudCopy.FontForLocale(GUI.skin.label.font);
        while (label.fontSize > 12 && label.CalcSize(title).x > width - 12 * scale) label.fontSize--;
        GUI.Label(new Rect(panel.x, top + 4 * scale, width, 34 * scale), title, label);
        label.font = GUI.skin.label.font;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(33 * scale));
        needleRowBottom = director.DrawFarmNeedleProgress(panel, safe);
        if(RecoverySling.FeatureEnabled && !RecoverySling.Active && director.ClearingFarm)needleRowBottom=SlingArt.Meter(center,needleRowBottom,scale,(float)director.slingCharge);
        if (Time.unscaledTime >= lastFloatExpiry)
        {
            GUI.color = previous;
            return;
        }
        if (!gifts) gifts = GetComponent<RecoveryViewerGifts>();
        float floatTop = needleRowBottom + (10f + (gifts ? gifts.GrassSenderHeight(safe.width / scale) : 0f)) * scale;
        foreach (var change in changes)
            if (change != null && (!reduced || change == latest))
                DrawChange(change, center, floatTop, scale, reduced);
        GUI.color = previous;
    }

    static readonly Color Gain = new Color(.49f, 1f, .55f);
    static readonly Color Loss = new Color(1f, .39f, .28f);

    void DrawChange(Change change, float center, float top, float scale, bool reduced)
    {
        float t = (Time.unscaledTime - change.Time) / AnimationDuration;
        if (t >= 1f) return;
        float travel = reduced ? 0 : t;
        float pop = reduced ? 1f : 1f + .45f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .24f));
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(41f * scale * pop));
        const float columnWidth = 220f;
        float available = columnWidth * scale;
        if (change.MeasuredSize != label.fontSize)
        {
            change.MeasuredSize = label.fontSize;
            change.MeasuredWidth = label.CalcSize(change.Content).x;
        }
        float measured = change.MeasuredWidth;
        if (measured > available)
            label.fontSize = Mathf.Max(1, Mathf.FloorToInt(label.fontSize * available / measured));
        float x = center + (change.Position.x + change.Side * 6f * travel) * scale;
        float y = top + (46f + change.Position.y - 8f * Mathf.Sin(Mathf.PI * travel)) * scale;
        var rect = new Rect(x - 240f * scale, y - 40f * scale, 480f * scale, 80f * scale);
        float alpha = 1f - Mathf.InverseLerp(.54f, 1f, t);
        var color = Color.Lerp(Color.white, change.Increase ? Gain : Loss, Mathf.Clamp01(t / .13f));
        color.a = alpha;
        label.normal.textColor = color;
        GUI.Label(rect, change.Content, label);
    }
}
internal static class FarmHudCopy
{
    internal enum Field { HayLeft, Draw, Available, Comments, Courier, LikeRule, AutoSpin, LikeGoalReached }
    private static Font myanmarFont;
    internal static Font FontForLocale(Font regular)
    {
        if (GameLocalization.CurrentCode != "my") return regular;
        if (!myanmarFont) myanmarFont = Font.CreateDynamicFontFromOSFont("Myanmar Text", 22);
        return myanmarFont ? myanmarFont : regular;
    }

    internal static string DrawSign => GameLocalization.CurrentCode switch
    {
        "en" => "Prize Draw", "zh-Hans" => "抽奖处", "zh-Hant" => "抽獎處",
        _ => Label(Field.Draw)
    };

    private static readonly System.Collections.Generic.Dictionary<string, string[]> Labels = new()
    {
        ["en"] = new[] { "Hay left", "Equipment draw", "Draws available", "5 “" + RecoveryAudienceEvents.CommentKeyword + "” comments", "Summon 1 Hay Courier", "Every {0} likes from viewers", "The mole automatically runs to the wheel and spins it once.", "Like goal reached! Starting the prize draw." },
        ["zh-Hans"] = new[] { "剩余稻草", "装备抽奖", "可抽次数", "5 条“" + RecoveryAudienceEvents.CommentKeyword + "”评论", "召唤 1 个送草小人", "全直播间每累计 {0} 个赞", "鼹鼠自动跑到转盘，到达后抽一次", "点赞已满，触发抽奖" },
        ["zh-Hant"] = new[] { "剩餘稻草", "裝備抽獎", "可抽次數", "5 則「" + RecoveryAudienceEvents.CommentKeyword + "」留言", "召喚 1 個送草小人", "全直播間每累積 {0} 個讚", "鼴鼠自動跑到轉盤，抵達後抽一次", "按讚數已達標，開始抽獎" },
        ["ja"] = new[] { "残りの干し草", "装備くじ", "残り回数", "「" + RecoveryAudienceEvents.CommentKeyword + "」コメント5件", "干し草の配達員を1人呼ぶ", "配信全体で「いいね」が{0}件たまるたびに", "モグラが自動で走ってルーレットを1回回す", "「いいね」が目標に到達！抽選開始！" },
        ["ko"] = new[] { "남은 건초", "장비 뽑기", "남은 뽑기", "“" + RecoveryAudienceEvents.CommentKeyword + "” 댓글 5개", "건초 배달원 1명 소환", "방송 전체에서 좋아요가 {0}개 쌓일 때마다", "두더지가 자동으로 달려가 룰렛을 한 번 돌려요", "좋아요 목표 달성! 추첨을 시작합니다." },
        ["de"] = new[] { "Heu übrig", "Ausrüstungslos", "Verfügbare Lose", "5 „" + RecoveryAudienceEvents.CommentKeyword + "“-Kommentare", "1 Heuboten rufen", "Für je {0} Likes aus dem Livestream", "Der Maulwurf läuft von selbst zum Rad und dreht es einmal.", "Like-Ziel erreicht! Die Verlosung startet." },
        ["fr"] = new[] { "Foin restant", "Tirage d’équipement", "Tirages disponibles", "5 commentaires « " + RecoveryAudienceEvents.CommentKeyword + " »", "Appeler un livreur de foin", "Tous les {0} « J’aime » du public", "La taupe court jusqu’à la roue et la fait tourner une fois.", "Objectif de likes atteint ! Le tirage commence." },
        ["es"] = new[] { "Heno restante", "Sorteo de equipo", "Sorteos disponibles", "5 comentarios «" + RecoveryAudienceEvents.CommentKeyword + "»", "Llama a un repartidor de heno", "Por cada {0} «me gusta» del público", "El topo corre hasta la ruleta y la hace girar una vez.", "¡Meta de «me gusta» alcanzada! Empieza el sorteo." },
        ["es-419"] = new[] { "Heno restante", "Sorteo de equipo", "Sorteos disponibles", "5 comentarios «" + RecoveryAudienceEvents.CommentKeyword + "»", "Llama a un repartidor de heno", "Por cada {0} «me gusta» del público", "El topo corre hasta la ruleta y la hace girar una vez.", "¡Llegamos a la meta de «me gusta»! Empieza el sorteo." },
        ["pt-BR"] = new[] { "Feno restante", "Sorteio de equipamento", "Sorteios disponíveis", "5 comentários “" + RecoveryAudienceEvents.CommentKeyword + "”", "Chamar 1 entregador de feno", "A cada {0} curtidas da live", "A toupeira corre até a roleta e a gira uma vez.", "Meta de curtidas atingida! O sorteio vai começar." },
        ["pt-PT"] = new[] { "Feno restante", "Sorteio de equipamento", "Sorteios disponíveis", "5 comentários «" + RecoveryAudienceEvents.CommentKeyword + "»", "Chamar 1 estafeta de feno", "Por cada {0} gostos do público", "A toupeira corre até à roda e dá-lhe uma volta.", "Meta de gostos atingida! O sorteio vai começar." },
        ["ru"] = new[] { "Осталось сена", "Розыгрыш снаряжения", "Доступно попыток", "5 комментариев «" + RecoveryAudienceEvents.CommentKeyword + "»", "Позвать доставщика сена", "За каждые {0} лайков от зрителей", "Крот сам бежит к колесу и крутит его один раз.", "Цель по лайкам достигнута! Начинаем розыгрыш." },
        ["pl"] = new[] { "Pozostałe siano", "Losowanie sprzętu", "Dostępne losowania", "5 komentarzy „" + RecoveryAudienceEvents.CommentKeyword + "”", "Wezwij kuriera z sianem", "Co {0} polubień od widzów", "Kret sam biegnie do koła i kręci nim raz.", "Cel polubień osiągnięty! Zaczynamy losowanie." },
        ["tr"] = new[] { "Kalan saman", "Ekipman çekilişi", "Çekiliş hakkı", "5 “" + RecoveryAudienceEvents.CommentKeyword + "” yorumu", "1 saman kuryesi çağır", "İzleyicilerden gelen her {0} beğenide", "Köstebek çarka koşup onu bir kez çevirir.", "Beğeni hedefine ulaşıldı! Çekiliş başlıyor." },
        ["uk"] = new[] { "Залишилося сіна", "Розіграш спорядження", "Доступно спроб", "5 коментарів «" + RecoveryAudienceEvents.CommentKeyword + "»", "Покликати кур’єра з сіном", "За кожні {0} вподобань від глядачів", "Кріт сам біжить до колеса й крутить його раз.", "Цілі за кількістю вподобань досягнуто! Починаємо розіграш." },
        ["it"] = new[] { "Fieno rimasto", "Estrazione attrezzi", "Estrazioni disponibili", "5 commenti “" + RecoveryAudienceEvents.CommentKeyword + "”", "Chiama un corriere del fieno", "Ogni {0} like del pubblico", "La talpa corre alla ruota e la gira una volta.", "Obiettivo di «Mi piace» raggiunto! Inizia l’estrazione." },
        ["th"] = new[] { "หญ้าแห้งที่เหลือ", "สุ่มอุปกรณ์", "จำนวนครั้งที่สุ่มได้", "5 ความคิดเห็น “" + RecoveryAudienceEvents.CommentKeyword + "”", "เรียกคนส่งหญ้าแห้ง 1 คน", "ทุก {0} ไลก์จากผู้ชมรวมกัน", "ตัวตุ่นจะวิ่งไปหมุนวงล้อหนึ่งครั้งโดยอัตโนมัติ", "ยอดไลก์ถึงเป้าแล้ว! เริ่มสุ่มรางวัล" },
        ["cs"] = new[] { "Zbývající seno", "Losování vybavení", "Dostupné losy", "5 komentářů „" + RecoveryAudienceEvents.CommentKeyword + "“", "Přivolej posla se senem", "Za každých {0} lajků od diváků", "Krtek sám doběhne ke kolu a jednou jím zatočí.", "Máme dost lajků! Losování začíná." },
        ["hu"] = new[] { "Maradék széna", "Eszközsorsolás", "Elérhető húzások", "5 „" + RecoveryAudienceEvents.CommentKeyword + "” hozzászólás", "Hívj egy szénafutárt", "A nézők minden {0} kedvelése után", "A vakond a kerékhez fut, és egyszer megpörgeti.", "Összegyűlt elég kedvelés! Indul a sorsolás." },
        ["nl"] = new[] { "Resterend hooi", "Gereedschapsloterij", "Beschikbare trekkingen", "5 reacties met ‘" + RecoveryAudienceEvents.CommentKeyword + "’", "Roep een hooikoerier", "Bij elke {0} likes van de kijkers", "De mol rent naar het rad en geeft het één draai.", "Het like-doel is bereikt! De trekking begint." },
        ["vi"] = new[] { "Cỏ khô còn lại", "Quay trang bị", "Lượt quay còn lại", "5 bình luận “" + RecoveryAudienceEvents.CommentKeyword + "”", "Gọi 1 người giao cỏ khô", "Cứ mỗi {0} lượt thích từ khán giả", "Chuột chũi tự chạy đến vòng quay và quay một lần.", "Đã đạt mục tiêu lượt thích! Bắt đầu quay thưởng." },
        ["da"] = new[] { "Hø tilbage", "Udstyrslotteri", "Ledige lodtrækninger", "5 “" + RecoveryAudienceEvents.CommentKeyword + "”-kommentarer", "Tilkald et høbud", "For hver {0} likes fra seerne", "Muldvarpen løber selv hen og drejer hjulet én gang.", "Målet for likes er nået! Lodtrækningen går i gang." },
        ["no"] = new[] { "Høy igjen", "Utstyrslotteri", "Tilgjengelige trekninger", "5 «" + RecoveryAudienceEvents.CommentKeyword + "»-kommentarer", "Tilkall et høybud", "For hver {0} likerklikk fra seerne", "Muldvarpen løper bort og snurrer hjulet én gang.", "Målet for likerklikk er nådd! Trekningen starter." },
        ["sv"] = new[] { "Hö kvar", "Utrustningslotteri", "Dragningar kvar", "5 ”" + RecoveryAudienceEvents.CommentKeyword + "”-kommentarer", "Kalla på ett höbud", "För varje {0} gillningar från tittarna", "Mullvaden springer till hjulet och snurrar det en gång.", "Gilla-målet är nått! Dragningen börjar." },
        ["fi"] = new[] { "Heinää jäljellä", "Varustearvonta", "Arvontoja jäljellä", "5 ”" + RecoveryAudienceEvents.CommentKeyword + "”-kommenttia", "Kutsu heinälähetti", "Aina kun katsojilta kertyy {0} tykkäystä", "Myyrä juoksee pyörälle ja pyöräyttää sitä kerran.", "Tykkäystavoite täynnä! Arvonta alkaa." },
        ["ro"] = new[] { "Fân rămas", "Tragere la sorți", "Trageri disponibile", "5 comentarii „" + RecoveryAudienceEvents.CommentKeyword + "”", "Cheamă un curier cu fân", "La fiecare {0} aprecieri de la spectatori", "Cârtița aleargă la roată și o învârte o dată.", "Am strâns suficiente aprecieri! Începe tragerea la sorți." },
        ["bg"] = new[] { "Оставащо сено", "Теглене на екипировка", "Налични тегления", "5 коментара „" + RecoveryAudienceEvents.CommentKeyword + "“", "Повикай куриер със сено", "На всеки {0} харесвания от зрителите", "Къртицата сама тича до колелото и го завърта веднъж.", "Целта за харесвания е постигната! Тегленето започва." },
        ["el"] = new[] { "Σανός που απομένει", "Κλήρωση εξοπλισμού", "Διαθέσιμες κληρώσεις", "5 σχόλια «" + RecoveryAudienceEvents.CommentKeyword + "»", "Κάλεσε έναν διανομέα σανού", "Για κάθε {0} «Μου αρέσει» από τους θεατές", "Ο τυφλοπόντικας τρέχει στον τροχό και τον γυρίζει μία φορά.", "Συμπληρώθηκαν τα «Μου αρέσει»! Αρχίζει η κλήρωση." },
        ["id"] = new[] { "Sisa jerami", "Undian peralatan", "Undian tersedia", "5 komentar “" + RecoveryAudienceEvents.CommentKeyword + "”", "Panggil 1 kurir jerami", "Tiap {0} suka dari penonton", "Tikus mondok berlari ke roda dan memutarnya sekali.", "Target suka tercapai! Undian dimulai." },
        ["ms"] = new[] { "Baki jerami", "Cabutan peralatan", "Cabutan tersedia", "5 komen “" + RecoveryAudienceEvents.CommentKeyword + "”", "Panggil 1 penghantar jerami", "Setiap {0} tanda suka daripada penonton", "Tikus mondok berlari ke roda dan memutarnya sekali.", "Sasaran tanda suka tercapai! Cabutan bermula." },
        ["ar"] = new[] { "التبن المتبقي", "سحب المعدات", "السحوبات المتاحة", "5 تعليقات بكلمة " + RecoveryAudienceEvents.CommentKeyword + "", "استدعاء ناقل تبن واحد", "مع كل {0} إعجاب من المشاهدين", "يركض الخلد تلقائيًا إلى العجلة ويديرها مرة واحدة.", "اكتمل عدد الإعجابات المطلوب! يبدأ السحب الآن." },
        ["az"] = new[] { "Qalan saman", "Avadanlıq püşkü", "Qalan çəkilişlər", "5 “" + RecoveryAudienceEvents.CommentKeyword + "” şərhi", "1 saman kuryeri çağır", "İzləyicilərdən gələn hər {0} bəyənmədə", "Köstəbək çarxa qaçıb onu bir dəfə fırladır.", "Bəyənmə hədəfinə çatdıq! Püşkatma başlayır." },
        ["my"] = new[] { "ကျန်ရှိသောမြက်ခြောက်", "ကိရိယာမဲနှိုက်ရန်", "မဲနှိုက်ခွင့်", "“" + RecoveryAudienceEvents.CommentKeyword + "” မှတ်ချက် ၅ ခု", "မြက်ခြောက်ပို့သူ ၁ ဦး ခေါ်ပါ", "ပရိသတ်ထံမှ လိုက်ခ် {0} ပြည့်တိုင်း", "ပွေးက ကံစမ်းဘီးဆီ ပြေးပြီး ဘီးကို တစ်ကြိမ်လှည့်မယ်။", "လိုက်ခ်အရေအတွက် ပြည့်သွားပြီ။ ကံစမ်းမဲ စတင်ပါပြီ။" },
        ["he"] = new[] { "חציר שנותר", "הגרלת ציוד", "הגרלות זמינות", "5 תגובות עם " + RecoveryAudienceEvents.CommentKeyword + "", "זימון שליח חציר אחד", "בכל {0} לייקים מהצופים", "החפרפרת רצה לגלגל ומסובבת אותו פעם אחת.", "הגענו ליעד הלייקים! ההגרלה מתחילה." },
        ["hr"] = new[] { "Preostalo sijeno", "Izvlačenje opreme", "Dostupna izvlačenja", "5 komentara „" + RecoveryAudienceEvents.CommentKeyword + "”", "Pozovi dostavljača sijena", "Za svakih {0} lajkova gledatelja", "Krtica sama otrči do kola i zavrti ga jednom.", "Prikupljeno je dovoljno lajkova! Izvlačenje počinje." },
    };

    internal static string Label(Field field)
    {
        if (!Labels.TryGetValue(GameLocalization.CurrentCode, out var row)) row = Labels["en"];
        return row[(int)field];
    }
}
