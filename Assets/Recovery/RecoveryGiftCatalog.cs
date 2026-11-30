using System;
// Catalog verified against Feishu YeLBdPSPfouJiuxLQytcveM6nSd, 2026-11-19.
public static class RecoveryGiftCatalog
{
    // Game Command Name values from Feishu document revision 392. Keys are game commands.
    public static string CommandName(string key) => key switch
    {
        "StrawSahur" => "Straw Sahur",
        "HaystackDrop" => "Haystack Drop",
        "RapidSweep" => "Rapid Sweep",
        "HotPotato" => "Hot Potato",
        "HayCourier" => "Hay Courier",
        "BeeSwarm" => "Bee Swarm",
        "HayBlower" => "Hay Blower",
        "HayVacuum" => "Hay Vacuum",
        "Yeet" => "Yeet Cannon",
        "HayRover" => "Hay Rover",
        "Jail" => "Jail",
        "Airdrop" => "Airdrop",
        "HarvestFlamethrower" => "Hay Flamethrower",
        "TralaleroTralala" or "PigParade" => "Tralalero Tralala",
        "StreamerClones" => "Clones",
        "HayRain" => "Hay Rain",
        "HayEngraving" => "Hay Engraving",
        "Tornado" => "Tornado",
        "MeteorLasso" => "Meteor Crash",
        "Airstrike" => "Airstrike",
        "StrawAscension" => "Straw Spotlight",
        _ => null
    };

    private static readonly string[] DisplayKeys =
    {
        "StrawSahur", "RapidSweep", "HotPotato", "HayCourier", "BeeSwarm", "HayBlower", "HayVacuum", "Yeet", "HayRover", "Jail", "Airdrop", "HarvestFlamethrower", "TralaleroTralala", "StreamerClones", "HayRain", "HayEngraving", "Tornado", "MeteorLasso", "Airstrike", "StrawAscension"
    };

    private static readonly System.Collections.Generic.Dictionary<string, string[]> DisplayNames = new(StringComparer.Ordinal)
    {
        ["cs"] = new[] { "Udeřit streamera", "Rychlé zametení", "Horký brambor", "Kurýr se senem", "Včelí roj", "Fukar na seno", "Vysavač na seno", "Vystřelovací kanón", "Sběrač sena", "Vězení", "Letecká zásilka", "Plamenomet na seno", "Útok žraloka", "Klony", "Déšť sena", "Rytina v seně", "Tornádo", "Dopad meteoritu", "Nálet", "Slaměný portrét" },
        ["da"] = new[] { "Slå streameren", "Hurtig fejning", "Varm kartoffel", "Høbud", "Bisværm", "Høblæser", "Høsuger", "Udkastningskanon", "Høsamler", "Fængsel", "Luftlevering", "Flammekaster til hø", "Hajangreb", "Kloner", "Høregn", "Indgravering i hø", "Tornado", "Meteornedslag", "Luftangreb", "Halmportræt" },
        ["fi"] = new[] { "Lyö striimaajaa", "Pikalakaisu", "Kuuma peruna", "Heinälähetti", "Mehiläisparvi", "Heinäpuhallin", "Heinäimuri", "Sinkotykki", "Heinäkeräin", "Vankila", "Ilmapudotus", "Heinänliekinheitin", "Hain rynnäkkö", "Kloonit", "Heinäsade", "Heinäkaiverrus", "Tornado", "Meteoriitin törmäys", "Ilmaisku", "Olkimuotokuva" },
        ["no"] = new[] { "Slå streameren", "Rask feiing", "Varm potet", "Høybud", "Bisverm", "Høyblåser", "Høysuger", "Utskytingskanon", "Høysanker", "Fengsel", "Flydropp", "Flammekaster for høy", "Haiangrep", "Kloner", "Høyregn", "Gravering i høyet", "Tornado", "Meteornedslag", "Luftangrep", "Halmportrett" },
        ["pt-PT"] = new[] { "Atingir o streamer", "Varrimento rápido", "Batata quente", "Estafeta do feno", "Enxame de abelhas", "Soprador de feno", "Aspirador de feno", "Canhão de lançamento", "Veículo de recolha de feno", "Prisão", "Entrega aérea", "Lança-chamas de feno", "Investida do tubarão", "Clones", "Chuva de feno", "Gravura no feno", "Tornado", "Impacto de meteorito", "Ataque aéreo", "Retrato de palha" },
        ["es-419"] = new[] { "Golpear al streamer", "Barrido rápido", "Papa caliente", "Repartidor de heno", "Enjambre de abejas", "Sopladora de heno", "Aspiradora de heno", "Cañón de lanzamiento", "Recolector de heno", "Cárcel", "Entrega aérea", "Lanzallamas para heno", "Embestida de tiburón", "Clones", "Lluvia de heno", "Grabado en el heno", "Tornado", "Impacto de meteorito", "Ataque aéreo", "Retrato de paja" },
        ["ar"] = new[] { "ضرب مقدم البث", "كنس سريع", "بطاطا ساخنة", "ناقل القش", "سرب نحل", "نافخ القش", "مكنسة شفط القش", "مدفع القذف", "عربة القش", "السجن", "إسقاط جوي", "قاذف لهب القش", "اندفاع القرش", "نسخ من اللاعب", "مطر القش", "نقش القش", "إعصار", "سقوط نيزك", "غارة جوية", "أضواء على القش" },
        ["he"] = new[] { "מכה לשדרן", "טאטוא מהיר", "תפוח אדמה לוהט", "שליח החציר", "נחיל דבורים", "מפוח חציר", "שואב חציר", "תותח שיגור", "רכב איסוף חציר", "כלא", "הצנחה", "להביור חציר", "הסתערות כריש", "כפילים", "גשם חציר", "חריטה בחציר", "טורנדו", "התרסקות מטאור", "תקיפה אווירית", "זרקור על הקש" },
        ["zh-Hans"] = new[] { "打主播", "快速清扫", "烫手山芋", "送草小人", "蜂群", "吹草机", "吸草机", "弹射大炮", "收草车", "监牢", "空投", "喷火除草", "鲨鱼冲撞", "分身", "草雨", "草堆刻字", "龙卷风", "陨石坠落", "空袭", "稻草聚光灯" },
        ["zh-Hant"] = new[] { "打實況主", "快速清掃", "燙手山芋", "送草小人", "蜂群", "吹草機", "吸草機", "彈射大砲", "收草車", "監牢", "空投", "噴火除草", "鯊魚衝撞", "分身", "草雨", "草堆刻字", "龍捲風", "隕石墜落", "空襲", "稻草聚光燈" },
        ["es"] = new[] { "Golpear al streamer", "Barrido rápido", "Patata caliente", "Repartidor de heno", "Enjambre de abejas", "Soplador de heno", "Aspiradora de heno", "Cañón lanzador", "Recolector de heno", "Cárcel", "Lanzamiento aéreo", "Lanzallamas para heno", "Embestida de tiburón", "Clones", "Lluvia de heno", "Grabado en heno", "Tornado", "Impacto de meteorito", "Ataque aéreo", "Foco sobre la paja" },
        ["pt-BR"] = new[] { "Acertar o streamer", "Varredura rápida", "Batata quente", "Entregador de feno", "Enxame de abelhas", "Soprador de feno", "Aspirador de feno", "Canhão de arremesso", "Veículo coletor de feno", "Prisão", "Entrega aérea", "Lança-chamas de feno", "Investida do tubarão", "Clones", "Chuva de feno", "Gravação no feno", "Tornado", "Impacto de meteoro", "Ataque aéreo", "Holofote na palha" },
        ["fr"] = new[] { "Frapper le streamer", "Balayage rapide", "Patate chaude", "Livreur de foin", "Essaim d’abeilles", "Souffleur à foin", "Aspirateur à foin", "Canon lanceur", "Véhicule ramasseur de foin", "Prison", "Largage aérien", "Lance-flammes à foin", "Charge du requin", "Clones", "Pluie de foin", "Gravure dans le foin", "Tornade", "Impact de météore", "Frappe aérienne", "Projecteur sur la paille" },
        ["de"] = new[] { "Streamer schlagen", "Schnelles Fegen", "Heiße Kartoffel", "Heubote", "Bienenschwarm", "Heugebläse", "Heusauger", "Schleuderkanone", "Heusammelwagen", "Gefängnis", "Luftabwurf", "Heu-Flammenwerfer", "Haiangriff", "Klone", "Heuregen", "Gravur im Heu", "Tornado", "Meteoriteneinschlag", "Luftangriff", "Stroh im Rampenlicht" },
        ["it"] = new[] { "Colpisci lo streamer", "Spazzata rapida", "Patata bollente", "Corriere del fieno", "Sciame di api", "Soffiatore per fieno", "Aspiratore per fieno", "Cannone lancia-persone", "Veicolo raccoglifieno", "Prigione", "Lancio aereo", "Lanciafiamme per fieno", "Carica dello squalo", "Cloni", "Pioggia di fieno", "Incisione nel fieno", "Tornado", "Impatto del meteorite", "Attacco aereo", "Riflettore sulla paglia" },
        ["nl"] = new[] { "Sla de streamer", "Snelle veeg", "Hete aardappel", "Hooikoerier", "Bijenzwerm", "Hooiblazer", "Hooizuiger", "Lanceerkanon", "Hooiwagen", "Gevangenis", "Luchtdropping", "Vlammenwerper voor hooi", "Haaienaanval", "Klonen", "Hooiregen", "Gravure in het hooi", "Tornado", "Meteoorinslag", "Luchtaanval", "Stro in de schijnwerpers" },
        ["sv"] = new[] { "Slå streamern", "Snabb sopning", "Het potatis", "Höbud", "Bisvärm", "Höblåsare", "Hösug", "Katapultkanon", "Höinsamlare", "Fängelse", "Nedsläpp från luften", "Eldkastare för hö", "Hajattack", "Kloner", "Höregn", "Gravyr i höet", "Tornado", "Meteornedslag", "Flyganfall", "Halm i strålkastarljuset" },
        ["pl"] = new[] { "Uderz streamera", "Szybkie zamiatanie", "Gorący ziemniak", "Dostawca siana", "Rój pszczół", "Dmuchawa do siana", "Odkurzacz do siana", "Działo wyrzutowe", "Pojazd do zbierania siana", "Więzienie", "Zrzut z powietrza", "Miotacz ognia do siana", "Szarża rekina", "Klony", "Deszcz siana", "Grawer w sianie", "Tornado", "Uderzenie meteorytu", "Nalot", "Słoma w świetle reflektora" },
        ["ru"] = new[] { "Удар по стримеру", "Быстрая уборка", "Горячая картошка", "Курьер сена", "Пчелиный рой", "Воздуходувка для сена", "Пылесос для сена", "Пушка-катапульта", "Машина для сбора сена", "Тюрьма", "Воздушный сброс", "Огнемёт для сена", "Таран акулы", "Клоны", "Сенной дождь", "Гравировка на сене", "Торнадо", "Падение метеорита", "Авиаудар", "Солома в луче прожектора" },
        ["uk"] = new[] { "Удар по стримеру", "Швидке підмітання", "Гаряча картопля", "Кур’єр сіна", "Рій бджіл", "Повітродувка для сіна", "Пилосос для сіна", "Гармата-катапульта", "Машина для збирання сіна", "В’язниця", "Повітряний скид", "Вогнемет для сіна", "Таран акули", "Клони", "Дощ із сіна", "Гравіювання на сіні", "Торнадо", "Падіння метеорита", "Авіаудар", "Солома в промені прожектора" },
        ["tr"] = new[] { "Yayıncıya vur", "Hızlı Süpürme", "Sıcak Patates", "Saman Kuryesi", "Arı Sürüsü", "Saman Üfleyici", "Saman Süpürgesi", "Fırlatma Topu", "Saman Toplama Aracı", "Hapis", "Havadan İkmal", "Saman Alev Makinesi", "Köpek balığı hücumu", "Klonlar", "Saman Yağmuru", "Samana İşleme", "Hortum", "Meteor Çarpması", "Hava Saldırısı", "Saman Sahne Işığında" },
        ["ja"] = new[] { "配信者をたたく", "お急ぎ掃除", "ホットポテト", "干し草配達人", "ハチの大群", "干し草ブロワー", "干し草バキューム", "人間大砲", "干し草回収車", "牢屋", "空中投下", "干し草火炎放射器", "サメの突進", "分身", "干し草の雨", "干し草彫刻", "竜巻", "隕石落下", "空爆", "わらのスポットライト" },
        ["ko"] = new[] { "스트리머 때리기", "빠른 쓸기", "뜨거운 감자", "건초 배달원", "벌떼", "건초 송풍기", "건초 청소기", "인간 대포", "건초 수거차", "감옥", "공중 투하", "건초 화염방사기", "상어 돌진", "복제인간", "건초비", "건초에 글자 새기기", "회오리바람", "운석 충돌", "공습", "짚더미 스포트라이트" },
        ["vi"] = new[] { "Đánh streamer", "Quét nhanh", "Khoai tây nóng", "Người giao cỏ khô", "Đàn ong", "Máy thổi cỏ khô", "Máy hút cỏ khô", "Pháo phóng người", "Xe gom cỏ khô", "Nhà tù", "Thả hàng từ trên không", "Súng phun lửa đốt cỏ", "Cá mập lao tới", "Bản sao", "Mưa cỏ khô", "Khắc trên cỏ khô", "Lốc xoáy", "Thiên thạch va chạm", "Không kích", "Ánh đèn trên rơm" },
        ["th"] = new[] { "ตีสตรีมเมอร์", "กวาดเร็ว", "มันฝรั่งร้อน", "คนส่งหญ้าแห้ง", "ฝูงผึ้ง", "เครื่องเป่าหญ้าแห้ง", "เครื่องดูดหญ้าแห้ง", "ปืนใหญ่ยิงคน", "รถเก็บหญ้าแห้ง", "คุก", "ทิ้งของทางอากาศ", "เครื่องพ่นไฟเผาหญ้า", "ฉลามพุ่งชน", "ร่างโคลน", "ฝนหญ้าแห้ง", "สลักบนกองหญ้า", "ทอร์นาโด", "อุกกาบาตพุ่งชน", "การโจมตีทางอากาศ", "สปอตไลต์ส่องฟาง" },
        ["id"] = new[] { "Pukul streamer", "Sapu Kilat", "Kentang Panas", "Kurir Jerami", "Kawanan Lebah", "Peniup Jerami", "Penyedot Jerami", "Meriam Pelontar", "Kendaraan Pengumpul Jerami", "Penjara", "Kiriman dari Udara", "Penyembur Api Jerami", "Serudukan hiu", "Klon", "Hujan Jerami", "Ukiran Jerami", "Tornado", "Hantaman Meteor", "Serangan Udara", "Sorotan Jerami" },
        ["ms"] = new[] { "Pukul penstrim", "Sapuan Pantas", "Kentang Panas", "Penghantar Rumput Kering", "Kawanan Lebah", "Peniup Rumput Kering", "Penyedut Rumput Kering", "Meriam Pelontar", "Kenderaan Pengutip Rumput Kering", "Penjara", "Bekalan dari Udara", "Penyembur Api Rumput Kering", "Rempuhan jerung", "Klon", "Hujan Rumput Kering", "Ukiran Rumput Kering", "Puting Beliung", "Hentaman Meteor", "Serangan Udara", "Jerami dalam Sorotan" },
        ["ro"] = new[] { "Lovește streamerul", "Măturare rapidă", "Cartof fierbinte", "Curier de fân", "Roi de albine", "Suflantă de fân", "Aspirator de fân", "Tun de lansare", "Vehicul de adunat fân", "Închisoare", "Parașutare", "Aruncător de flăcări pentru fân", "Atacul rechinului", "Clone", "Ploaie de fân", "Gravură în fân", "Tornadă", "Impact de meteorit", "Atac aerian", "Reflector pe paie" },
        ["hr"] = new[] { "Udari streamera", "Brzo metenje", "Vrući krumpir", "Dostavljač sijena", "Roj pčela", "Puhač sijena", "Usisavač sijena", "Top za lansiranje", "Vozilo za skupljanje sijena", "Zatvor", "Zračno izbacivanje", "Bacač plamena za sijeno", "Nalet morskog psa", "Klonovi", "Kiša sijena", "Gravura u sijenu", "Tornado", "Udar meteora", "Zračni napad", "Slama pod reflektorom" },
        ["hu"] = new[] { "Üsd meg a streamert", "Gyors söprés", "Forró krumpli", "Szénafutár", "Méhraj", "Szénafúvó", "Szénaszívó", "Kilövőágyú", "Szénagyűjtő jármű", "Börtön", "Légi ledobás", "Szénaégető lángszóró", "Cáparoham", "Klónok", "Szénaeső", "Vésés a szénába", "Tornádó", "Meteorbecsapódás", "Légicsapás", "Szalma a reflektorfényben" },
        ["el"] = new[] { "Χτύπα τον στρίμερ", "Γρήγορο σκούπισμα", "Καυτή πατάτα", "Διανομέας σανού", "Σμήνος μελισσών", "Φυσητήρας σανού", "Ηλεκτρική σκούπα σανού", "Κανόνι εκτόξευσης", "Όχημα συλλογής σανού", "Φυλακή", "Ρίψη από αέρος", "Φλογοβόλο σανού", "Έφοδος καρχαρία", "Κλώνοι", "Βροχή σανού", "Χάραξη στον σανό", "Ανεμοστρόβιλος", "Πρόσκρουση μετεωρίτη", "Αεροπορική επίθεση", "Άχυρο στο προσκήνιο" },
        ["bg"] = new[] { "Удар по стриймъра", "Бързо метене", "Горещ картоф", "Куриер на сено", "Рояк пчели", "Духалка за сено", "Прахосмукачка за сено", "Оръдие за изстрелване", "Машина за събиране на сено", "Затвор", "Въздушно пускане", "Огнехвъргачка за сено", "Атака на акула", "Клонинги", "Дъжд от сено", "Гравиране в сеното", "Торнадо", "Удар на метеорит", "Въздушен удар", "Слама под прожектора" },
        ["az"] = new[] { "Yayımçını vur", "Sürətli süpürmə", "Qaynar kartof", "Ot kuryeri", "Arı sürüsü", "Ot üfürən", "Ot sovuran", "Atıcı top", "Ot yığan maşın", "Həbsxana", "Havadan atma", "Ot üçün odsaçan", "Köpəkbalığı hücumu", "Klonlar", "Ot yağışı", "Ot üzərində oyma", "Tornado", "Meteor zərbəsi", "Hava hücumu", "Projektor altında saman" },
        ["my"] = new[] { "တိုက်ရိုက်ထုတ်လွှင့်သူကို ရိုက်ပါ", "အမြန်လှည်းခြင်း", "အာလူးပူ", "မြက်ခြောက်ပို့သမား", "ပျားအုပ်", "မြက်ခြောက်မှုတ်စက်", "မြက်ခြောက်စုပ်စက်", "ပစ်လွှတ်အမြောက်", "မြက်ခြောက်သိမ်းယာဉ်", "ထောင်", "လေကြောင်းမှ ပစ္စည်းချခြင်း", "မြက်ခြောက်မီးမှုတ်စက်", "ငါးမန်း ဝင်တိုက်ခြင်း", "ပုံတူများ", "မြက်ခြောက်မိုး", "မြက်ခြောက်ပုံပေါ် စာထွင်းခြင်း", "လေဆင်နှာမောင်း", "ဥက္ကာခဲ ဝင်တိုက်ခြင်း", "လေကြောင်းတိုက်ခိုက်မှု", "ကောက်ရိုးပေါ် မီးမောင်း" },
    };

    public static string LocalizedName(string key)
    {
        string source = CommandName(key);
        if (key == "PigParade") key = "TralaleroTralala";
        if (key == "HaystackDrop") key = "StrawSahur";
        if (key == "StrawSahur") source = "Hit the Streamer";
        if (key == "TralaleroTralala") source = "Shark Charge";

        int index = Array.IndexOf(DisplayKeys, key);
        return index >= 0 && DisplayNames.TryGetValue(NeedleInAHaystack.GameLocalization.CurrentCode, out var names)
            ? names[index]
            : source;
    }


    public static string Label(string key)
    {
        switch(key)
        {
            case "BananaPeel": return "Banana Peel · 1 coins";
            case "Yeet": return "Yeet · 10 coins";
            case "HotPotato": return "Hot Potato · 10 coins";
            case "SendHome": return "Send Home · 20 coins";
            case "FlipScreen": return "Flip Screen · 20 coins";
            case "PillTrip": return "Pill Trip · 30 coins";
            case "Helpers": return "Helpers · 30 coins";
            case "ReleaseJail": return "Jail Break · 100 coins";
            case "RemoveWorker": return "Remove Worker · 100 coins";
            case "Jail": return "Jail · 199 coins";
            case "Airdrop": return "Airdrop · 299 coins";
            case "HayRain": return "Hay Rain · 299 coins";
            case "PigParade": return "Pig Parade · 399 coins";
            case "HayRover": return "Hay Rover · 399 coins";
            case "WhiteHole": return "White Hole · 500 coins";
            case "BlackHole": return "Black Hole · 500 coins";
            case "HayDrone": return "Hay Drone · 1000 coins";
            case "ResetGameNow": return "Reset Pile · 1000 coins";
            case "Airstrike": return "Airstrike · 3000 coins";
            case "Tornado": return "Tornado · 3000 coins";
            case "ShrinkStreamer": return "Shrink Streamer";
            case RecoveryHayCourier.GiftName: return "Hay Courier";
            case RecoveryStreamerClones.GiftName: return $"Streamer Clones · {RecoveryStreamerClones.SquadSize} for {RecoveryStreamerClones.Duration:0}s";
            case RecoveryRapidSweep.GiftName: return "Rapid Sweep";
            case RecoveryHayBlower.GiftName: return "Hay Blower"; case "HaystackDrop": return "Haystack Drop";
            case "BeeSwarm": return "Bee Swarm";
            case RecoveryHayVacuum.GiftName: return "Hay Vacuum";
            default: return key;
        }
    }
}
