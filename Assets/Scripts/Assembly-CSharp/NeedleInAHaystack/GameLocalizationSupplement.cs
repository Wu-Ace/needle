using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace NeedleInAHaystack
{
    internal static class GameLocalizationSupplement
    {
        private static readonly string[] Languages = { "ar", "az", "my", "he", "hr" };
        private static readonly Dictionary<string, TMP_FontAsset> Fonts = new Dictionary<string, TMP_FontAsset>();
        private static readonly Dictionary<string, string> VisualText = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly string[][] Rows = Array.ConvertAll(Copy.Split('\n'), line => line.TrimEnd('\r').Split('|'));
        private static readonly Dictionary<string, Dictionary<string, string>> Imported = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        private static readonly string[] FarmOpeningKeys = { "Move the mouse to look around", "Click or hold the left mouse button to clear hay", "Uncover the buried chest", "Hay clearing mode", "Manual clearing", "Automatic clearing", "Move close and face the hay to clear it automatically" };
        private static readonly Dictionary<string, string[]> FarmOpeningRows = new Dictionary<string, string[]>
        {
            ["zh-Hans"] = new[] { "移动鼠标转动镜头", "单击或长按鼠标左键清草", "露出埋在草堆里的宝箱", "清草模式", "手动", "自动", "靠近并面向草堆，就会自动清草" },
            ["zh-Hant"] = new[] { "移動滑鼠轉動鏡頭", "點擊或長按滑鼠左鍵清除乾草", "找出埋在乾草堆裡的寶箱", "清草模式", "手動", "自動", "靠近並面向草堆，就會自動清草" },
            ["ru"] = new[] { "Двигайте мышь для обзора", "Нажмите или удерживайте левую кнопку мыши, чтобы убрать сено", "Откройте скрытый под сеном сундук", "Режим уборки сена", "Вручную", "Автоматически", "Подойдите к сену и повернитесь к нему, чтобы убрать его автоматически" },
            ["es"] = new[] { "Mueve el ratón para mirar", "Pulsa o mantén pulsado el botón izquierdo para quitar el heno", "Deja al descubierto el cofre enterrado", "Modo de retirar heno", "Manual", "Automático", "Acércate al heno y míralo para retirarlo automáticamente" },
            ["es-419"] = new[] { "Mueve el mouse para mirar", "Haz clic o mantén presionado el botón izquierdo para quitar el heno", "Deja al descubierto el cofre enterrado", "Modo de retirar heno", "Manual", "Automático", "Acércate al heno y míralo para retirarlo automáticamente" },
            ["pt-BR"] = new[] { "Mova o mouse para olhar", "Clique ou segure o botão esquerdo para remover o feno", "Revele o baú enterrado", "Modo de remoção do feno", "Manual", "Automático", "Aproxime-se do feno e olhe para ele para removê-lo automaticamente" },
            ["pt-PT"] = new[] { "Move o rato para olhar", "Clica ou mantém premido o botão esquerdo para remover o feno", "Destapa o baú enterrado", "Modo de remoção do feno", "Manual", "Automático", "Aproxima-te do feno e olha para ele para o removeres automaticamente" },
            ["de"] = new[] { "Bewege die Maus zum Umsehen", "Linke Maustaste klicken oder halten, um Heu zu räumen", "Lege die vergrabene Truhe frei", "Heu räumen", "Manuell", "Automatisch", "Geh nah ans Heu und schau es an, um es automatisch zu räumen" },
            ["ja"] = new[] { "マウスを動かして視点を変える", "左クリックまたは長押しで干し草を取り除く", "干し草に埋もれた宝箱を見つけよう", "干し草の除去モード", "手動", "自動", "干し草に近づいてそちらを向くと、自動で取り除けます" },
            ["fr"] = new[] { "Déplacez la souris pour regarder", "Cliquez ou maintenez le bouton gauche pour dégager le foin", "Dégagez le coffre enfoui", "Déblaiement du foin", "Manuel", "Automatique", "Approchez-vous du foin et regardez-le pour le dégager automatiquement" },
            ["pl"] = new[] { "Poruszaj myszą, aby się rozglądać", "Kliknij lub przytrzymaj lewy przycisk myszy, aby usuwać siano", "Odsłoń zakopaną skrzynię", "Tryb usuwania siana", "Ręczny", "Automatyczny", "Podejdź do siana i spójrz na nie, aby usunąć je automatycznie" },
            ["ko"] = new[] { "마우스를 움직여 시점 돌리기", "마우스 왼쪽 버튼을 클릭하거나 길게 눌러 건초 치우기", "건초에 묻힌 상자를 드러내세요", "건초 제거 모드", "수동", "자동", "건초에 가까이 가서 바라보면 자동으로 치웁니다" },
            ["tr"] = new[] { "Etrafa bakmak için fareyi hareket ettir", "Samanı temizlemek için sol fare tuşuna tıkla veya basılı tut", "Gömülü sandığı ortaya çıkar", "Saman temizleme modu", "Manuel", "Otomatik", "Samanı otomatik temizlemek için yanına git ve ona bak" },
            ["uk"] = new[] { "Рухайте мишею, щоб оглядатися", "Натисніть або утримуйте ліву кнопку миші, щоб прибрати сіно", "Відкопайте сховану в сіні скриню", "Режим прибирання сіна", "Вручну", "Автоматично", "Підійдіть до сіна й погляньте на нього, щоб прибрати його автоматично" },
            ["it"] = new[] { "Muovi il mouse per guardarti intorno", "Fai clic o tieni premuto il tasto sinistro per rimuovere il fieno", "Porta alla luce il forziere sepolto", "Modalità di rimozione del fieno", "Manuale", "Automatica", "Avvicinati al fieno e guardalo per rimuoverlo automaticamente" },
            ["th"] = new[] { "ขยับเมาส์เพื่อมองไปรอบ ๆ", "คลิกหรือกดปุ่มซ้ายของเมาส์ค้างไว้เพื่อเอาหญ้าแห้งออก", "เผยหีบสมบัติที่ฝังอยู่", "โหมดเก็บหญ้าแห้ง", "ด้วยตนเอง", "อัตโนมัติ", "เดินเข้าใกล้แล้วหันหน้าเข้าหาหญ้าแห้งเพื่อเก็บโดยอัตโนมัติ" },
            ["cs"] = new[] { "Pohybem myši se rozhlížej", "Klikni nebo podrž levé tlačítko myši a odstraň seno", "Odkryj zakopanou truhlu", "Režim odklízení sena", "Ruční", "Automatický", "Přistup k senu a podívej se na něj, aby se automaticky odklidilo" },
            ["hu"] = new[] { "Az egér mozgatásával nézhetsz körül", "Kattints a bal egérgombbal vagy tartsd lenyomva a széna eltávolításához", "Tárd fel az elásott ládát", "Szénaeltakarítás módja", "Kézi", "Automatikus", "Menj közel a szénához, és nézz rá az automatikus eltakarításhoz" },
            ["nl"] = new[] { "Beweeg de muis om rond te kijken", "Klik of houd de linkermuisknop ingedrukt om hooi weg te halen", "Leg de begraven kist bloot", "Hooi ruimen", "Handmatig", "Automatisch", "Loop naar het hooi en kijk ernaar om het automatisch te ruimen" },
            ["vi"] = new[] { "Di chuyển chuột để nhìn xung quanh", "Nhấp hoặc giữ nút chuột trái để dọn cỏ khô", "Làm lộ chiếc rương bị vùi", "Chế độ dọn cỏ khô", "Thủ công", "Tự động", "Đến gần và nhìn vào cỏ khô để tự động dọn cỏ" },
            ["da"] = new[] { "Bevæg musen for at se dig omkring", "Klik eller hold venstre museknap nede for at fjerne hø", "Afdæk den begravede kiste", "Rydning af hø", "Manuel", "Automatisk", "Gå hen til høet og se på det for at rydde det automatisk" },
            ["no"] = new[] { "Beveg musen for å se deg rundt", "Klikk eller hold venstre museknapp inne for å fjerne høy", "Avdekk den nedgravde kisten", "Rydding av høy", "Manuell", "Automatisk", "Gå bort til høyet og se på det for å rydde det automatisk" },
            ["sv"] = new[] { "Rör musen för att se dig omkring", "Klicka eller håll ned vänster musknapp för att rensa bort hö", "Frilägg den begravda kistan", "Höröjning", "Manuell", "Automatisk", "Gå fram till höet och titta på det för att röja det automatiskt" },
            ["fi"] = new[] { "Katsele ympärillesi liikuttamalla hiirtä", "Poista heinää napsauttamalla hiiren vasenta painiketta tai pitämällä sitä pohjassa", "Paljasta hautautunut arkku", "Heinän raivaustapa", "Manuaalinen", "Automaattinen", "Lähesty heinää ja katso sitä, niin se raivataan automaattisesti" },
            ["ro"] = new[] { "Mișcă mouse-ul pentru a privi în jur", "Apasă scurt sau ține apăsat butonul stâng al mouse-ului pentru a îndepărta fânul", "Scoate la iveală cufărul îngropat", "Mod de îndepărtare a fânului", "Manual", "Automat", "Apropie-te de fân și privește spre el pentru a-l îndepărta automat" },
            ["bg"] = new[] { "Движи мишката, за да се оглеждаш", "Щракни или задръж левия бутон на мишката, за да разчистиш сеното", "Разкрий заровения сандък", "Режим за разчистване на сено", "Ръчен", "Автоматичен", "Приближи се до сеното и погледни към него, за да го разчистиш автоматично" },
            ["el"] = new[] { "Κούνησε το ποντίκι για να κοιτάξεις γύρω", "Κάνε κλικ ή κράτα πατημένο το αριστερό κουμπί του ποντικιού για να μαζέψεις το σανό", "Ξεσκέπασε το θαμμένο σεντούκι", "Λειτουργία απομάκρυνσης σανού", "Χειροκίνητη", "Αυτόματη", "Πλησίασε τον σανό και κοίταξέ τον για να απομακρυνθεί αυτόματα" },
            ["id"] = new[] { "Gerakkan mouse untuk melihat sekitar", "Klik atau tahan tombol kiri mouse untuk menyingkirkan jerami", "Singkap peti yang terkubur", "Mode pembersihan jerami", "Manual", "Otomatis", "Dekati dan hadapi jerami untuk menyingkirkannya secara otomatis" },
            ["ms"] = new[] { "Gerakkan tetikus untuk melihat sekeliling", "Klik atau tahan butang kiri tetikus untuk mengalihkan rumput kering", "Dedahkan peti yang tertimbus", "Mod mengalihkan rumput kering", "Manual", "Automatik", "Dekati dan hadap rumput kering untuk mengalihkannya secara automatik" },
            ["ar"] = new[] { "حرّك الفأرة للنظر حولك", "انقر زر الفأرة الأيسر أو اضغط عليه مطولًا لإزالة القش", "اكشف الصندوق المدفون", "وضع إزالة القش", "يدوي", "تلقائي", "اقترب من القش وانظر إليه لإزالته تلقائيًا" },
            ["az"] = new[] { "Ətrafa baxmaq üçün siçanı hərəkət etdir", "Otu təmizləmək üçün siçanın sol düyməsini kliklə və ya basılı saxla", "Basdırılmış sandığı üzə çıxar", "Ot təmizləmə rejimi", "Əl ilə", "Avtomatik", "Otu avtomatik təmizləmək üçün ona yaxınlaş və ona tərəf bax" },
            ["my"] = new[] { "ပတ်ဝန်းကျင်ကို ကြည့်ရန် မောက်စ်ကို ရွှေ့ပါ", "မြက်ခြောက်ကို ဖယ်ရန် မောက်စ်ဘယ်ခလုတ်ကို တစ်ချက်နှိပ်ပါ သို့မဟုတ် ဖိထားပါ", "မြက်ခြောက်အောက်မှာ မြုပ်နေတဲ့ သေတ္တာကို ဖော်ပါ", "မြက်ခြောက်ရှင်းလင်းပုံ", "ကိုယ်တိုင်", "အလိုအလျောက်", "မြက်ခြောက်ကို အလိုအလျောက်ရှင်းရန် အနားသို့သွားပြီး ၎င်းဘက်သို့ လှည့်ပါ" },
            ["he"] = new[] { "הזיזו את העכבר כדי להביט סביב", "לחצו או החזיקו את לחצן העכבר השמאלי כדי לפנות חציר", "חשפו את התיבה הקבורה", "מצב פינוי חציר", "ידני", "אוטומטי", "התקרבו לחציר והביטו בו כדי לפנות אותו אוטומטית" },
            ["hr"] = new[] { "Pomiči miš za pogled uokolo", "Klikni ili drži lijevu tipku miša za uklanjanje sijena", "Otkrij zakopanu škrinju", "Način uklanjanja sijena", "Ručni", "Automatski", "Priđi sijenu i pogledaj prema njemu da se automatski ukloni" },
        };

        private static readonly Dictionary<string, (string Results, string Continue)> FarmRevealRows = new()
        {
            ["ar"] = ("عرض النتائج", "تابع البحث"),
            ["az"] = ("Nəticələrə bax", "Axtarışa davam et"),
            ["bg"] = ("Виж резултатите", "Продължи търсенето"),
            ["cs"] = ("Zobrazit výsledky", "Pokračovat v hledání"),
            ["da"] = ("Se resultater", "Fortsæt med at lede"),
            ["de"] = ("Ergebnisse ansehen", "Weitersuchen"),
            ["el"] = ("Δείτε τα αποτελέσματα", "Συνεχίστε την αναζήτηση"),
            ["es"] = ("Ver resultados", "Seguir buscando"),
            ["fi"] = ("Näytä tulokset", "Jatka etsimistä"),
            ["fr"] = ("Voir les résultats", "Continuer à chercher"),
            ["he"] = ("הצגת תוצאות", "המשך חיפוש"),
            ["hr"] = ("Pogledaj rezultate", "Nastavi tražiti"),
            ["hu"] = ("Eredmények megtekintése", "Keresés folytatása"),
            ["id"] = ("Lihat hasil", "Lanjut mencari"),
            ["it"] = ("Vedi i risultati", "Continua a cercare"),
            ["ja"] = ("結果を見る", "探索を続ける"),
            ["ko"] = ("결과 보기", "계속 찾기"),
            ["ms"] = ("Lihat keputusan", "Teruskan mencari"),
            ["my"] = ("ရလဒ်များကို ကြည့်ရန်", "ဆက်ရှာရန်"),
            ["nl"] = ("Resultaten bekijken", "Verder zoeken"),
            ["no"] = ("Se resultater", "Fortsett å lete"),
            ["pl"] = ("Zobacz wyniki", "Szukaj dalej"),
            ["pt-BR"] = ("Ver resultados", "Continuar procurando"),
            ["pt-PT"] = ("Ver resultados", "Continuar a procurar"),
            ["ro"] = ("Vezi rezultatele", "Continuă căutarea"),
            ["ru"] = ("Посмотреть результаты", "Продолжить поиск"),
            ["sv"] = ("Visa resultat", "Fortsätt leta"),
            ["th"] = ("ดูผลลัพธ์", "ค้นหาต่อ"),
            ["tr"] = ("Sonuçları gör", "Aramaya devam et"),
            ["uk"] = ("Переглянути результати", "Продовжити пошук"),
            ["vi"] = ("Xem kết quả", "Tiếp tục tìm"),
            ["zh-Hans"] = ("查看结算", "继续找针"),
            ["zh-Hant"] = ("查看結算", "繼續找針"),
        };

        private static readonly string[] FarmResultKeys =
        {
            "All {0} needles found", "Most hay added", "Most hay cleared",
            "No hay added this round", "No hay cleared this round"
        };

        private static readonly Dictionary<string, string[]> FarmResultRows = new()
        {
            ["ar"] = new[] { "تم العثور على جميع الإبر ({0})", "أكثر من أضاف قشًا", "أكثر من أزال قشًا", "لم يُضف قش في هذه الجولة", "لم يُزل قش في هذه الجولة", "وضع إزالة القش", "يدوي", "تلقائي", "اقترب من القش وانظر إليه لإزالته تلقائيًا" },
            ["az"] = new[] { "Bütün iynələr tapıldı ({0})", "Ən çox ot əlavə edənlər", "Ən çox ot təmizləyənlər", "Bu raundda ot əlavə edilmədi", "Bu raundda ot təmizlənmədi", "Ot təmizləmə rejimi", "Əl ilə", "Avtomatik", "Otu avtomatik təmizləmək üçün ona yaxınlaş və ona tərəf bax" },
            ["bg"] = new[] { "Намерени са всички игли ({0})", "Най-много добавено сено", "Най-много разчистено сено", "Няма добавено сено в този рунд", "Няма разчистено сено в този рунд", "Режим за разчистване на сено", "Ръчен", "Автоматичен", "Приближи се до сеното и погледни към него, за да го разчистиш автоматично" },
            ["cs"] = new[] { "Nalezeny všechny jehly ({0})", "Nejvíc přidaného sena", "Nejvíc odstraněného sena", "V tomto kole se nepřidalo seno", "V tomto kole se neodstranilo seno", "Režim odklízení sena", "Ruční", "Automatický", "Přistup k senu a podívej se na něj, aby se automaticky odklidilo" },
            ["da"] = new[] { "Alle {0} nåle er fundet", "Mest hø tilføjet", "Mest hø fjernet", "Intet hø tilføjet i denne runde", "Intet hø fjernet i denne runde", "Rydning af hø", "Manuel", "Automatisk", "Gå hen til høet og se på det for at rydde det automatisk" },
            ["de"] = new[] { "Alle {0} Nadeln gefunden", "Meistes Heu hinzugefügt", "Meistes Heu entfernt", "In dieser Runde wurde kein Heu hinzugefügt", "In dieser Runde wurde kein Heu entfernt", "Heu räumen", "Manuell", "Automatisch", "Geh nah ans Heu und schau es an, um es automatisch zu räumen" },
            ["el"] = new[] { "Βρέθηκαν όλες οι βελόνες ({0})", "Περισσότερο σανό προστέθηκε", "Περισσότερο σανό αφαιρέθηκε", "Δεν προστέθηκε σανό σε αυτόν τον γύρο", "Δεν αφαιρέθηκε σανό σε αυτόν τον γύρο", "Λειτουργία απομάκρυνσης σανού", "Χειροκίνητη", "Αυτόματη", "Πλησίασε τον σανό και κοίταξέ τον για να απομακρυνθεί αυτόματα" },
            ["es"] = new[] { "Encontraste las {0} agujas", "Más heno añadido", "Más heno retirado", "No se añadió heno en esta ronda", "No se retiró heno en esta ronda", "Modo de retirar heno", "Manual", "Automático", "Acércate al heno y míralo para retirarlo automáticamente" },
            ["fi"] = new[] { "Kaikki {0} neulaa löytyivät", "Eniten heinää lisätty", "Eniten heinää poistettu", "Tällä kierroksella ei lisätty heinää", "Tällä kierroksella ei poistettu heinää", "Heinän raivaustapa", "Manuaalinen", "Automaattinen", "Lähesty heinää ja katso sitä, niin se raivataan automaattisesti" },
            ["fr"] = new[] { "Les {0} aiguilles ont été trouvées", "Plus de foin ajouté", "Plus de foin retiré", "Aucun foin ajouté cette manche", "Aucun foin retiré cette manche", "Déblaiement du foin", "Manuel", "Automatique", "Approchez-vous du foin et regardez-le pour le dégager automatiquement" },
            ["he"] = new[] { "כל המחטים נמצאו ({0})", "הכי הרבה חציר נוסף", "הכי הרבה חציר פונה", "לא נוסף חציר בסיבוב הזה", "לא פונה חציר בסיבוב הזה", "מצב פינוי חציר", "ידני", "אוטומטי", "התקרבו לחציר והביטו בו כדי לפנות אותו אוטומטית" },
            ["hr"] = new[] { "Pronađene su sve igle ({0})", "Najviše dodanog sijena", "Najviše uklonjenog sijena", "U ovoj rundi nije dodano sijeno", "U ovoj rundi nije uklonjeno sijeno", "Način uklanjanja sijena", "Ručni", "Automatski", "Priđi sijenu i pogledaj prema njemu da se automatski ukloni" },
            ["hu"] = new[] { "Mind a(z) {0} tű megvan", "Legtöbb hozzáadott széna", "Legtöbb eltávolított széna", "Ebben a körben nem adtak hozzá szénát", "Ebben a körben nem távolítottak el szénát", "Szénaeltakarítás módja", "Kézi", "Automatikus", "Menj közel a szénához, és nézz rá az automatikus eltakarításhoz" },
            ["id"] = new[] { "Semua {0} jarum ditemukan", "Penambah jerami terbanyak", "Pembersih jerami terbanyak", "Tidak ada jerami yang ditambahkan ronde ini", "Tidak ada jerami yang dibersihkan ronde ini", "Mode pembersihan jerami", "Manual", "Otomatis", "Dekati dan hadapi jerami untuk menyingkirkannya secara otomatis" },
            ["it"] = new[] { "Trovati tutti i {0} aghi", "Più fieno aggiunto", "Più fieno rimosso", "Nessun fieno aggiunto in questo round", "Nessun fieno rimosso in questo round", "Modalità di rimozione del fieno", "Manuale", "Automatica", "Avvicinati al fieno e guardalo per rimuoverlo automaticamente" },
            ["ja"] = new[] { "針を全{0}本発見！", "干し草追加ランキング", "干し草除去ランキング", "このラウンドで追加された干し草はありません", "このラウンドで除去された干し草はありません", "干し草の除去モード", "手動", "自動", "干し草に近づいてそちらを向くと、自動で取り除けます" },
            ["ko"] = new[] { "바늘 {0}개를 모두 찾았습니다", "건초 추가 순위", "건초 제거 순위", "이번 라운드에 추가된 건초가 없습니다", "이번 라운드에 제거된 건초가 없습니다", "건초 제거 모드", "수동", "자동", "건초에 가까이 가서 바라보면 자동으로 치웁니다" },
            ["ms"] = new[] { "Kesemua {0} jarum ditemui", "Penambah jerami terbanyak", "Pembuang jerami terbanyak", "Tiada jerami ditambah dalam pusingan ini", "Tiada jerami dibuang dalam pusingan ini", "Mod mengalihkan rumput kering", "Manual", "Automatik", "Dekati dan hadap rumput kering untuk mengalihkannya secara automatik" },
            ["my"] = new[] { "အပ် {0} ချောင်းလုံး ရှာတွေ့ပြီ", "မြက်ခြောက် အများဆုံးထည့်သူ", "မြက်ခြောက် အများဆုံးရှင်းသူ", "ဒီပွဲမှာ မြက်ခြောက် မထည့်ခဲ့ပါ", "ဒီပွဲမှာ မြက်ခြောက် မရှင်းခဲ့ပါ", "မြက်ခြောက်ရှင်းလင်းပုံ", "ကိုယ်တိုင်", "အလိုအလျောက်", "မြက်ခြောက်ကို အလိုအလျောက်ရှင်းရန် အနားသို့သွားပြီး ၎င်းဘက်သို့ လှည့်ပါ" },
            ["nl"] = new[] { "Alle {0} naalden gevonden", "Meeste hooi toegevoegd", "Meeste hooi verwijderd", "Deze ronde is geen hooi toegevoegd", "Deze ronde is geen hooi verwijderd", "Hooi ruimen", "Handmatig", "Automatisch", "Loop naar het hooi en kijk ernaar om het automatisch te ruimen" },
            ["no"] = new[] { "Alle {0} nåler er funnet", "Mest høy lagt til", "Mest høy fjernet", "Ikke noe høy lagt til denne runden", "Ikke noe høy fjernet denne runden", "Rydding av høy", "Manuell", "Automatisk", "Gå bort til høyet og se på det for å rydde det automatisk" },
            ["pl"] = new[] { "Znaleziono wszystkie igły ({0})", "Najwięcej dodanego siana", "Najwięcej usuniętego siana", "W tej rundzie nie dodano siana", "W tej rundzie nie usunięto siana", "Tryb usuwania siana", "Ręczny", "Automatyczny", "Podejdź do siana i spójrz na nie, aby usunąć je automatycznie" },
            ["pt-BR"] = new[] { "Todas as {0} agulhas encontradas", "Mais feno adicionado", "Mais feno removido", "Nenhum feno adicionado nesta rodada", "Nenhum feno removido nesta rodada", "Modo de remoção do feno", "Manual", "Automático", "Aproxime-se do feno e olhe para ele para removê-lo automaticamente" },
            ["pt-PT"] = new[] { "Encontradas as {0} agulhas", "Mais feno adicionado", "Mais feno removido", "Nenhum feno adicionado nesta ronda", "Nenhum feno removido nesta ronda", "Modo de remoção do feno", "Manual", "Automático", "Aproxima-te do feno e olha para ele para o removeres automaticamente" },
            ["ro"] = new[] { "Au fost găsite toate cele {0} ace", "Cel mai mult fân adăugat", "Cel mai mult fân îndepărtat", "Nu s-a adăugat fân în această rundă", "Nu s-a îndepărtat fân în această rundă", "Mod de îndepărtare a fânului", "Manual", "Automat", "Apropie-te de fân și privește spre el pentru a-l îndepărta automat" },
            ["ru"] = new[] { "Найдены все иглы ({0})", "Больше всего сена добавлено", "Больше всего сена убрано", "В этом раунде сено не добавляли", "В этом раунде сено не убирали", "Режим уборки сена", "Вручную", "Автоматически", "Подойдите к сену и повернитесь к нему, чтобы убрать его автоматически" },
            ["sv"] = new[] { "Alla {0} nålar hittades", "Mest hö tillagt", "Mest hö borttaget", "Inget hö lades till den här rundan", "Inget hö togs bort den här rundan", "Höröjning", "Manuell", "Automatisk", "Gå fram till höet och titta på det för att röja det automatiskt" },
            ["th"] = new[] { "พบเข็มครบทั้ง {0} เล่มแล้ว", "เพิ่มหญ้าแห้งมากที่สุด", "เก็บหญ้าแห้งมากที่สุด", "รอบนี้ไม่มีการเพิ่มหญ้าแห้ง", "รอบนี้ไม่มีการเก็บหญ้าแห้ง", "โหมดเก็บหญ้าแห้ง", "ด้วยตนเอง", "อัตโนมัติ", "เดินเข้าใกล้แล้วหันหน้าเข้าหาหญ้าแห้งเพื่อเก็บโดยอัตโนมัติ" },
            ["tr"] = new[] { "{0} iğnenin tamamı bulundu", "En çok saman ekleyenler", "En çok saman temizleyenler", "Bu turda saman eklenmedi", "Bu turda saman temizlenmedi", "Saman temizleme modu", "Manuel", "Otomatik", "Samanı otomatik temizlemek için yanına git ve ona bak" },
            ["uk"] = new[] { "Знайдено всі голки ({0})", "Найбільше доданого сіна", "Найбільше прибраного сіна", "У цьому раунді сіно не додавали", "У цьому раунді сіно не прибирали", "Режим прибирання сіна", "Вручну", "Автоматично", "Підійдіть до сіна й погляньте на нього, щоб прибрати його автоматично" },
            ["vi"] = new[] { "Đã tìm đủ {0} cây kim", "Thêm nhiều cỏ khô nhất", "Dọn nhiều cỏ khô nhất", "Không có cỏ khô được thêm trong lượt này", "Không có cỏ khô được dọn trong lượt này", "Chế độ dọn cỏ khô", "Thủ công", "Tự động", "Đến gần và nhìn vào cỏ khô để tự động dọn cỏ" },
            ["zh-Hans"] = new[] { "已找到本关全部 {0} 根针", "加草榜", "清草榜", "本局暂无加草贡献", "本局暂无清草贡献", "清草模式", "手动", "自动", "靠近并面向草堆，就会自动清草" },
            ["zh-Hant"] = new[] { "已找到本關全部 {0} 根針", "加草榜", "清草榜", "本局暫無加草貢獻", "本局暫無清草貢獻", "清草模式", "手動", "自動", "靠近並面向草堆，就會自動清草" },
        };

        internal static void AddTranslations(string code, Dictionary<string, string> destination)
        {
            int column = Array.IndexOf(Languages, code) + 1;
            foreach (var entry in LoadImported(code))
                destination[GameLocalization.Canonical(entry.Key)] = entry.Value;

            if (Guides.TryGetValue(code == "es-419" ? "es" : code == "pt-PT" ? "pt-BR" : code, out var guide))
            {
                for (int index = 0; index < GuideSources.Length; index++)
                    destination[GuideSources[index]] = guide[index + 1];
            }

            if (FarmHudRows.TryGetValue(code == "es-419" ? "es" : code, out var hudRow))
                for(int i=0;i<FarmHudKeys.Length;i++) destination[GameLocalization.Canonical(FarmHudKeys[i])]=hudRow[i];
            if (FarmOpeningRows.TryGetValue(code, out var openingRow))
                for (int index = 0; index < FarmOpeningKeys.Length; index++)
                    destination[GameLocalization.Canonical(FarmOpeningKeys[index])] = openingRow[index];
            if (FarmRevealRows.TryGetValue(code == "es-419" ? "es" : code, out var reveal))
            {
                destination[GameLocalization.Canonical("View results")] = reveal.Results;
                destination[GameLocalization.Canonical("Continue searching")] = reveal.Continue;
            }
            if (FarmResultRows.TryGetValue(code == "es-419" ? "es" : code, out var resultRow))
                for (int index = 0; index < FarmResultKeys.Length; index++)
                    destination[GameLocalization.Canonical(FarmResultKeys[index])] = resultRow[index];
            if (column == 0)
                return;

            foreach (string[] row in Rows)
                destination[row[0]] = row[column];
        }

        internal static string ImportedText(string source, string code) =>
            LoadImported(code).TryGetValue(source, out var translation) ? translation : source;

        private static Dictionary<string, string> LoadImported(string code)
        {
            if (Imported.TryGetValue(code, out var loaded))
                return loaded;

            string path = Path.Combine(Application.streamingAssetsPath, "GameLocalization", code + ".json");
            try
            {
                if (File.Exists(path))
                    loaded = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
            {
                Debug.LogWarning($"Could not load game language {code}: {error.Message}");
            }

            loaded = loaded ?? new Dictionary<string, string>();
            Imported.Add(code, loaded);
            return loaded;
        }

        internal static bool HasTranslations(string code)
        {
            return Array.IndexOf(Languages, code) >= 0;
        }

        internal static Dictionary<long, string> LoadTableGaps(string code)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "GameLocalizationGaps", code + ".json");
            try
            {
                return File.Exists(path)
                    ? JsonConvert.DeserializeObject<Dictionary<long, string>>(File.ReadAllText(path))
                    : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
            {
                Debug.LogWarning($"Could not load supplemental localization IDs for {code}: {error.Message}");
                return null;
            }
        }

        internal static string LaunchLanguage()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 1; i < arguments.Length; i++)
            {
                const string option = "--language";
                if (arguments[i].StartsWith(option + "=", StringComparison.Ordinal))
                    return GameLocalization.NormalizeCode(arguments[i].Substring(option.Length + 1));

                if (arguments[i] == option && i + 1 < arguments.Length)
                    return GameLocalization.NormalizeCode(arguments[i + 1]);
            }

            return null;
        }

        internal static string OsFontName(string code)
        {
            switch (code)
            {
                case "ar":
                case "he":
                    return "Arial";
                case "my":
                    return "Myanmar Text";
                default:
                    return null;
            }
        }

        internal static bool IsSystemFont(TMP_FontAsset font) => Fonts.ContainsValue(font);

        internal static TMP_FontAsset Font(string code)
        {
            string name = OsFontName(code);
            if (name == null)
                return null;
            if (Fonts.TryGetValue(code, out var font))
                return font;

            string fileName = code == "my" ? "mmrtext.ttf" : "arial.ttf";
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), fileName);
            if (File.Exists(path))
                font = TMP_FontAsset.CreateFontAsset(path, 0, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024);

            if (font != null)
            {
                font.name = name + " (system)";
                font.isMultiAtlasTexturesEnabled = true;
            }
            Fonts[code] = font;
            return font;
        }

        // TMP and legacy IMGUI take visual-order text on Windows. Keep markup and
        // opaque player text intact when shaping local UI phrases.
        internal static string ForDisplay(string text, string code)
        {
            if ((code != "ar" && code != "he") || string.IsNullOrEmpty(text))
                return text;

            if (text.IndexOf('<') >= 0 || !Array.Exists(text.ToCharArray(), c => c >= '\u0590' && c <= '\u06ff'))
                return text;

            string key = code + text;
            if (VisualText.TryGetValue(key, out var visual))
                return visual;

            visual = string.Join("\n", Array.ConvertAll(text.Split('\n'), line => ShapeLine(line, code == "ar")));
            if (VisualText.Count >= 512)
                VisualText.Clear();
            VisualText[key] = visual;
            return visual;
        }

        private static string ShapeLine(string line, bool arabic)
        {
            if (line.Length == 0)
                return line;

            try
            {
                char[] source = line.ToCharArray();
                var result = new char[source.Length * 2];
                int error = 0;
                if (arabic)
                {
                    // U_SHAPE_LETTERS_SHAPE with logical input and grow/shrink enabled.
                    int length = u_shapeArabic(source, source.Length, result, result.Length, 8, ref error);
                    if (error > 0)
                        return line;
                    source = new string(result, 0, length).ToCharArray();
                    error = 0;
                }

                IntPtr bidi = ubidi_open();
                if (bidi == IntPtr.Zero)
                    return line;

                GCHandle pinned = GCHandle.Alloc(source, GCHandleType.Pinned);
                try
                {
                    ubidi_setPara(bidi, pinned.AddrOfPinnedObject(), source.Length, 1, IntPtr.Zero, ref error);
                    if (error > 0)
                        return line;

                    // Keep combining marks with their base and mirror punctuation.
                    int length = ubidi_writeReordered(bidi, result, result.Length, 3, ref error);
                    return error > 0 ? line : new string(result, 0, length);
                }
                finally
                {
                    ubidi_close(bidi);
                    pinned.Free();
                }
            }
            catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException)
            {
                return line;
            }
        }

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int u_shapeArabic([In] char[] source, int length, [Out] char[] destination, int capacity, uint options, ref int error);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr ubidi_open();

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void ubidi_close(IntPtr bidi);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void ubidi_setPara(IntPtr bidi, IntPtr source, int length, byte level, IntPtr embeddingLevels, ref int error);

        [DllImport("icu.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int ubidi_writeReordered(IntPtr bidi, [Out] char[] destination, int capacity, ushort options, ref int error);


        static readonly string[] FarmHudKeys = {"Like Chest", "A chest drops every 300 likes", "Send gifts to help the player", "Send gifts to slow the player down"};
        static readonly Dictionary<string,string[]> FarmHudRows = new Dictionary<string,string[]> {
            {"az",new[]{"Bəyənmə sandığı", "300 bəyənməyə bir sandıq", "Oyunçuya kömək et", "Oyunçunu ləngit"}},
            {"bg",new[]{"Сандък за харесвания", "Сандък на всеки 300 харесвания", "Помогни на играча", "Забави играча"}},
            {"cs",new[]{"Truhla za lajky", "Za 300 lajků spadne truhla", "Pomoz hráči", "Zpomal hráče"}},
            {"da",new[]{"Kiste for likes", "En kiste for hver 300 likes", "Hjælp spilleren", "Brems spilleren"}},
            {"de",new[]{"Like-Truhe", "Eine Truhe pro 300 Likes", "Hilf dem Spieler", "Bremse den Spieler"}},
            {"el",new[]{"Σεντούκι από likes", "Ένα σεντούκι ανά 300 likes", "Βοήθησε τον παίκτη", "Καθυστέρησε τον παίκτη"}},
            {"es",new[]{"Cofre por likes", "Un cofre cada 300 likes", "Ayuda al jugador", "Frena al jugador"}},
            {"fi",new[]{"Tykkäysarkku", "Arkku jokaista 300 tykkäystä kohti", "Auta pelaajaa", "Hidasta pelaajaa"}},
            {"fr",new[]{"Coffre de likes", "Un coffre tous les 300 likes", "Aidez le joueur", "Ralentissez le joueur"}},
            {"hr",new[]{"Škrinja za lajkove", "Škrinja za svakih 300 lajkova", "Pomozi igraču", "Uspori igrača"}},
            {"hu",new[]{"Lájkláda", "300 lájkonként érkezik egy láda", "Segíts a játékosnak", "Lassítsd a játékost"}},
            {"id",new[]{"Peti suka", "Satu peti tiap 300 suka", "Bantu pemain", "Perlambat pemain"}},
            {"it",new[]{"Forziere dei like", "Un forziere ogni 300 like", "Aiuta il giocatore", "Rallenta il giocatore"}},
            {"ja",new[]{"いいね宝箱", "300いいねごとに宝箱が落下", "ギフトで応援", "ギフトでおじゃま"}},
            {"ko",new[]{"좋아요 상자", "좋아요 300개마다 상자 투하", "선물로 돕기", "선물로 방해하기"}},
            {"ms",new[]{"Peti suka", "Satu peti setiap 300 suka", "Bantu pemain", "Perlahankan pemain"}},
            {"my",new[]{"အကြိုက်သေတ္တာ", "အကြိုက် 300 တိုင်း သေတ္တာတစ်လုံး ကျလာမည်", "ကစားသမားကို ကူညီပါ", "ကစားသမားကို နှောင့်နှေးစေပါ"}},
            {"nl",new[]{"Likekist", "Een kist per 300 likes", "Help de speler", "Vertraag de speler"}},
            {"no",new[]{"Kiste for likerklikk", "En kiste per 300 likerklikk", "Hjelp spilleren", "Brems spilleren"}},
            {"pl",new[]{"Skrzynia za lajki", "Skrzynia za każde 300 lajków", "Pomóż graczowi", "Spowolnij gracza"}},
            {"pt-BR",new[]{"Baú de curtidas", "Um baú a cada 300 curtidas", "Ajude o jogador", "Atrase o jogador"}},
            {"pt-PT",new[]{"Baú de gostos", "Um baú por cada 300 gostos", "Ajuda o jogador", "Atrasa o jogador"}},
            {"ro",new[]{"Cufăr din aprecieri", "Un cufăr la fiecare 300 de aprecieri", "Ajută jucătorul", "Încetinește jucătorul"}},
            {"ru",new[]{"Сундук за лайки", "Сундук за каждые 300 лайков", "Помогите игроку", "Замедлите игрока"}},
            {"sv",new[]{"Gillakista", "En kista per 300 gillningar", "Hjälp spelaren", "Bromsa spelaren"}},
            {"th",new[]{"หีบจากยอดไลก์", "หีบตกลงมาทุก 300 ไลก์", "ช่วยผู้เล่น", "ขัดขวางผู้เล่น"}},
            {"tr",new[]{"Beğeni sandığı", "Her 300 beğenide bir sandık düşer", "Oyuncuya yardım et", "Oyuncuyu yavaşlat"}},
            {"uk",new[]{"Скриня за вподобайки", "Скриня за кожні 300 вподобайок", "Допоможіть гравцеві", "Сповільніть гравця"}},
            {"vi",new[]{"Rương lượt thích", "Mỗi 300 lượt thích sẽ thả một rương", "Giúp người chơi", "Cản trở người chơi"}},
        };
        internal static readonly string[] GuideSources =
        {
            "Dig by hand and pick up any needles you uncover.",
            "Sell hay, then buy better tools and machines at the market.",
            "Follow the Milestone at the top. Continue resumes your saved run.",
            "LIVE Studio gifts can clear hay, refill the pile, or disrupt your dig.",
            "Press P to simulate a gift. Press F8 to choose a gift to test.",
            "Find needles and take them to the collection board.",
            "Reset the pile when you want to search again.",
            "Back to overview",
            "Help & play guide",
        };

        private static readonly Dictionary<string, string[]> Guides = CreateGuides();

        private static Dictionary<string, string[]> CreateGuides()
        {
            var guides = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (string line in GuideCopy.Split('\n'))
            {
                string[] row = line.TrimEnd('\r').Split('|');
                guides.Add(row[0], row);
            }
            return guides;
        }

        private const string GuideCopy = @"ar|احفر بيدك والتقط أي إبرة تعثر عليها.|بع القش، ثم اشتر أدوات وآلات أفضل من السوق.|اتبع الهدف المرحلي أعلى الشاشة. اختر «متابعة اللعب» لاستئناف جولتك المحفوظة.|يمكن لهدايا LIVE Studio إزالة القش أو ملء الكومة مجددًا أو عرقلة الحفر.|اضغط P لمحاكاة هدية. واضغط F8 لاختيار هدية لاختبارها.|اعثر على الإبر وخذها إلى لوحة المجموعة.|أعد ضبط الكومة عندما تريد البحث من جديد.|العودة إلى النظرة العامة|المساعدة ودليل اللعب
az|Əllə qaz və tapdığın iynələri götür.|Quru otu sat, sonra bazardan daha yaxşı alətlər və maşınlar al.|Ekranın yuxarısındakı mərhələ hədəfini izlə. «Oyuna davam et» yadda saxladığın oyunu açır.|LIVE Studio hədiyyələri otu təmizləyə, yığını yenidən doldura və ya qazmağına mane ola bilər.|Hədiyyəni sınaqdan keçirmək üçün P düyməsini bas. Hədiyyə seçmək üçün F8 düyməsini bas.|İynələri tap və kolleksiya lövhəsinə apar.|Yenidən axtarmaq istədikdə yığını sıfırla.|İcmala qayıt|Kömək və oyun bələdçisi
bg|Разравяй с ръце и прибирай иглите, които откриеш.|Продай сеното и купи по-добри инструменти и машини от пазара.|Следвай целта за етапа горе на екрана. „Продължи играта“ зарежда запазената игра.|Подаръците от LIVE Studio могат да разчистят сеното, да напълнят купата или да попречат на ровенето.|Натисни P за пробен подарък. Натисни F8, за да избереш подарък за проба.|Намери иглите и ги занеси до таблото на колекцията.|Възстанови купата, когато искаш да търсиш отново.|Назад към прегледа|Помощ и ръководство
de|Grabe mit den Händen und sammle die Nadeln ein, die du freilegst.|Verkaufe Heu und kaufe auf dem Markt bessere Werkzeuge und Maschinen.|Folge dem Meilenstein oben. Mit „Spiel fortsetzen“ lädst du deinen Spielstand.|Geschenke über LIVE Studio können Heu entfernen, den Haufen auffüllen oder dich beim Graben stören.|Drücke P, um ein Geschenk zu simulieren. Mit F8 wählst du ein Geschenk zum Testen.|Finde Nadeln und bringe sie zur Sammlungstafel.|Setze den Haufen zurück, wenn du erneut suchen möchtest.|Zurück zur Übersicht|Hilfe und Spielanleitung
el|Σκάψε με τα χέρια και μάζεψε όσες βελόνες βρεις.|Πούλησε σανό και αγόρασε καλύτερα εργαλεία και μηχανήματα στην αγορά.|Ακολούθησε τον στόχο του σταδίου στην κορυφή. Η «Συνέχεια» ανοίγει το αποθηκευμένο παιχνίδι.|Τα δώρα του LIVE Studio μπορούν να αφαιρέσουν σανό, να γεμίσουν ξανά τη στοίβα ή να εμποδίσουν το σκάψιμο.|Πάτησε P για προσομοίωση δώρου. Πάτησε F8 για να επιλέξεις δώρο για δοκιμή.|Βρες βελόνες και πήγαινέ τες στον πίνακα συλλογής.|Επαναφέρε τη στοίβα όταν θέλεις να ψάξεις ξανά.|Πίσω στην επισκόπηση|Βοήθεια και οδηγός παιχνιδιού
cs|Hrab rukama a sbírej nalezené jehly.|Prodej seno a na trhu kup lepší nástroje a stroje.|Sleduj cíl nahoře. Volbou Pokračovat načteš uloženou hru.|Dárky z LIVE Studia mohou seno odstranit, přidat nebo ti zkomplikovat hledání.|Stiskni P pro simulaci dárku. Klávesou F8 vyber dárek k vyzkoušení.|Najdi jehly a odnes je na sběratelskou tabuli.|Až budeš chtít hledat znovu, obnov kupku sena.|Zpět na přehled|Nápověda a herní příručka
da|Grav med hænderne, og saml de nåle op, du finder.|Sælg hø, og køb bedre redskaber og maskiner på markedet.|Følg målet øverst. Vælg Fortsæt for at indlæse dit gemte spil.|Gaver fra LIVE Studio kan fjerne hø, fylde stakken op eller forstyrre din søgen.|Tryk på P for at simulere en gave. Tryk på F8 for at vælge en gave at teste.|Find nåle, og tag dem med til samlingstavlen.|Nulstil høstakken, når du vil lede igen.|Tilbage til oversigten|Hjælp og spilvejledning
no|Grav med hendene og plukk opp nålene du finner.|Selg høy og kjøp bedre redskaper og maskiner på markedet.|Følg målet øverst. Velg Fortsett for å laste inn det lagrede spillet.|Gaver fra LIVE Studio kan fjerne høy, fylle opp stakken eller forstyrre letingen.|Trykk P for å simulere en gave. Trykk F8 for å velge en gave å teste.|Finn nåler og ta dem med til samlingstavlen.|Nullstill høystakken når du vil lete igjen.|Tilbake til oversikten|Hjelp og spillveiledning
fi|Kaiva käsin ja poimi löytämäsi neulat.|Myy heinää ja osta torilta parempia työkaluja ja koneita.|Seuraa yläreunan tavoitetta. Jatka-valinta avaa tallennetun pelin.|LIVE Studion lahjat voivat poistaa heinää, kasvattaa kasaa tai vaikeuttaa etsintää.|Simuloi lahjaa painamalla P. Valitse testattava lahja painamalla F8.|Etsi neuloja ja vie ne kokoelmataululle.|Palauta heinäkasa, kun haluat etsiä uudelleen.|Takaisin yleiskatsaukseen|Ohjeet ja peliopas
es|Escarba con las manos y recoge las agujas que encuentres.|Vende heno y compra mejores herramientas y máquinas en el mercado.|Sigue el objetivo de la parte superior. «Continuar partida» carga tu partida guardada.|Los regalos de LIVE Studio pueden quitar heno, volver a llenar el montón o entorpecer tu búsqueda.|Pulsa P para simular un regalo. Pulsa F8 para elegir un regalo y probarlo.|Encuentra agujas y llévalas al tablón de la colección.|Reinicia el montón cuando quieras buscar de nuevo.|Volver al resumen|Ayuda y guía de juego
fr|Creuse à la main et ramasse les aiguilles que tu découvres.|Vends du foin, puis achète de meilleurs outils et des machines au marché.|Suis l’objectif affiché en haut. « Continuer la partie » reprend ta sauvegarde.|Les cadeaux LIVE Studio peuvent retirer du foin, remplir le tas ou gêner tes recherches.|Appuie sur P pour simuler un cadeau. Appuie sur F8 pour choisir un cadeau à tester.|Trouve des aiguilles et apporte-les au tableau de collection.|Réinitialise le tas quand tu veux reprendre les recherches.|Retour à la vue d’ensemble|Aide et guide de jeu
he|חפרו בידיים ואספו את המחטים שתגלו.|מכרו חציר וקנו כלים ומכונות טובים יותר בשוק.|עקבו אחר יעד השלב שמופיע למעלה. ״המשך משחק״ יטען את המשחק השמור.|מתנות מ-LIVE Studio יכולות לפנות חציר, למלא מחדש את הערמה או להפריע לחפירה.|לחצו על P כדי לדמות מתנה. לחצו על F8 כדי לבחור מתנה לבדיקה.|מצאו מחטים והביאו אותן ללוח האוסף.|אפסו את הערמה כשתרצו לחפש שוב.|חזרה לסקירה|עזרה ומדריך משחק
hr|Kopaj rukama i pokupi svaku iglu koju pronađeš.|Prodaj sijeno, a zatim na tržnici kupi bolje alate i strojeve.|Prati cilj prikazan na vrhu zaslona. Opcija „Nastavi igru” učitava spremljenu igru.|Darovi iz LIVE Studija mogu ukloniti sijeno, ponovno napuniti plast ili omesti kopanje.|Pritisni P za simulaciju dara. Pritisni F8 za odabir dara za testiranje.|Pronađi igle i odnesi ih na ploču zbirke.|Vrati plast u početno stanje kada želiš ponovno tražiti.|Natrag na pregled|Pomoć i vodič za igru
hu|Kézzel áss, és szedd fel a megtalált tűket.|Adj el szénát, majd vegyél jobb szerszámokat és gépeket a piacon.|Kövesd a fent látható mérföldkövet. A „Játék folytatása” betölti a mentésedet.|A LIVE Studio-ajándékok eltávolíthatják a szénát, feltölthetik a kazlat vagy akadályozhatják az ásást.|A P billentyűvel ajándékot szimulálhatsz. Az F8-cal kiválaszthatod a kipróbálandó ajándékot.|Keresd meg a tűket, és vidd őket a gyűjtőtáblához.|Állítsd vissza a kazlat, amikor újra keresni szeretnél.|Vissza az áttekintéshez|Súgó és játékútmutató
id|Gali dengan tangan dan pungut jarum yang kamu temukan.|Jual jerami, lalu beli alat dan mesin yang lebih baik di pasar.|Ikuti target tahap di bagian atas. Pilih “Lanjutkan permainan” untuk membuka simpananmu.|Hadiah LIVE Studio bisa membersihkan jerami, mengisi kembali tumpukan, atau mengganggu penggalian.|Tekan P untuk menyimulasikan hadiah. Tekan F8 untuk memilih hadiah yang ingin diuji.|Temukan jarum dan bawa ke papan koleksi.|Atur ulang tumpukan saat ingin mencari lagi.|Kembali ke ringkasan|Bantuan dan panduan bermain
it|Scava con le mani e raccogli gli aghi che trovi.|Vendi il fieno e compra attrezzi e macchinari migliori al mercato.|Segui il traguardo in alto. «Continua partita» carica il tuo salvataggio.|I regali di LIVE Studio possono rimuovere il fieno, riempire il mucchio o ostacolare lo scavo.|Premi P per simulare un regalo. Premi F8 per scegliere un regalo da provare.|Trova gli aghi e portali alla bacheca della collezione.|Ripristina il mucchio quando vuoi cercare di nuovo.|Torna al riepilogo|Aiuto e guida al gioco
ja|手で干し草をかき分け、見つけた針を拾いましょう。|干し草を売り、市場でより良い道具や機械を買いましょう。|画面上部の目標に従いましょう。「ゲームを続ける」でセーブしたゲームを再開できます。|LIVE Studio のギフトで、干し草が減ったり、山が補充されたり、作業を邪魔されたりします。|P キーでギフトをシミュレートします。F8 キーでテストするギフトを選べます。|針を見つけてコレクションボードに持っていきましょう。|もう一度探したいときは、干し草の山をリセットしましょう。|概要に戻る|ヘルプと遊び方
ko|손으로 건초를 헤치고 발견한 바늘을 주우세요.|건초를 팔아 시장에서 더 좋은 도구와 기계를 사세요.|화면 위의 단계 목표를 따르세요. ‘게임 계속하기’를 누르면 저장한 게임을 이어 할 수 있습니다.|LIVE Studio 선물은 건초를 치우거나 다시 채우거나 파는 작업을 방해할 수 있습니다.|P를 눌러 선물을 시뮬레이션하세요. F8을 눌러 테스트할 선물을 고르세요.|바늘을 찾아 수집 게시판으로 가져가세요.|다시 찾고 싶을 때 건초 더미를 초기화하세요.|개요로 돌아가기|도움말 및 플레이 안내
ms|Selongkar dengan tangan dan kutip jarum yang dijumpai.|Jual rumput kering, kemudian beli alatan dan mesin yang lebih baik di pasar.|Ikuti sasaran peringkat di bahagian atas. Pilih “Sambung permainan” untuk membuka simpanan anda.|Hadiah LIVE Studio boleh mengalihkan rumput kering, mengisi semula timbunan atau mengganggu kerja mengorek.|Tekan P untuk mensimulasikan hadiah. Tekan F8 untuk memilih hadiah yang hendak diuji.|Cari jarum dan bawa ke papan koleksi.|Tetapkan semula timbunan apabila mahu mencari lagi.|Kembali ke ringkasan|Bantuan dan panduan permainan
my|လက်ဖြင့် တူးဖော်ပြီး တွေ့သမျှအပ်များကို ကောက်ယူပါ။|မြက်ခြောက်ကို ရောင်းပြီး ဈေးတွင် ပိုကောင်းသော ကိရိယာနှင့် စက်များကို ဝယ်ပါ။|မျက်နှာပြင်ထိပ်ရှိ အဆင့်ရည်မှန်းချက်ကို လိုက်လုပ်ပါ။ ဆက်ကစားရန်ကို ရွေးလျှင် သိမ်းထားသည့် ဂိမ်းကို ပြန်ဖွင့်ပေးပါမည်။|LIVE Studio မှ လက်ဆောင်များက မြက်ခြောက်ကို ရှင်းပေးခြင်း၊ ပုံထဲ ပြန်ဖြည့်ခြင်း သို့မဟုတ် တူးဖော်မှုကို အနှောင့်အယှက်ပေးခြင်း ပြုနိုင်သည်။|လက်ဆောင်တစ်ခု စမ်းသပ်ရန် P ကို နှိပ်ပါ။ စမ်းသပ်မည့် လက်ဆောင်ကို ရွေးရန် F8 ကို နှိပ်ပါ။|အပ်များကို ရှာပြီး စုစည်းမှုပြဘုတ်သို့ ယူသွားပါ။|ထပ်ရှာချင်လျှင် မြက်ခြောက်ပုံကို မူလအတိုင်း ပြန်ထားပါ။|အနှစ်ချုပ်သို့ ပြန်ရန်|အကူအညီနှင့် ကစားနည်းလမ်းညွှန်
nl|Graaf met je handen en raap de naalden op die je vindt.|Verkoop hooi en koop beter gereedschap en machines op de markt.|Volg de mijlpaal bovenaan. Met ‘Spel hervatten’ laad je je opgeslagen spel.|Cadeaus via LIVE Studio kunnen hooi weghalen, de hoop aanvullen of het graven verstoren.|Druk op P om een cadeau te simuleren. Druk op F8 om een cadeau te kiezen en te testen.|Vind naalden en breng ze naar het verzamelbord.|Zet de hooiberg terug als je opnieuw wilt zoeken.|Terug naar het overzicht|Hulp en speluitleg
pl|Przekopuj siano rękami i podnoś znalezione igły.|Sprzedaj siano i kup na targu lepsze narzędzia i maszyny.|Wykonuj cel etapu u góry ekranu. „Kontynuuj grę” wczytuje zapis.|Prezenty z LIVE Studio mogą usuwać siano, uzupełniać stóg lub utrudniać kopanie.|Naciśnij P, aby zasymulować prezent. Naciśnij F8, aby wybrać prezent do przetestowania.|Znajdź igły i zanieś je na tablicę kolekcji.|Zresetuj stóg, kiedy zechcesz znów szukać.|Wróć do podsumowania|Pomoc i instrukcja gry
pt-BR|Cave com as mãos e recolha as agulhas que encontrar.|Venda feno e compre ferramentas e máquinas melhores no mercado.|Siga o objetivo mostrado no topo. Selecione “Continuar jogo” para retomar seu jogo salvo.|Os presentes do LIVE Studio podem limpar feno, reabastecer a pilha ou atrapalhar a escavação.|Pressione P para simular um presente. Pressione F8 para escolher um presente para testar.|Encontre agulhas e leve-as ao quadro da coleção.|Reinicie a pilha quando quiser procurar novamente.|Voltar à visão geral|Ajuda e guia do jogo
ro|Sapă cu mâna și ridică acele pe care le găsești.|Vinde fânul, apoi cumpără unelte și mașini mai bune din piață.|Urmează obiectivul etapei afișat sus. „Continuă jocul” încarcă jocul salvat.|Cadourile din LIVE Studio pot îndepărta fânul, reface grămada sau îngreuna săpatul.|Apasă P pentru a simula un cadou. Apasă F8 pentru a alege un cadou de testat.|Găsește ace și du-le la panoul colecției.|Resetează grămada când vrei să cauți din nou.|Înapoi la prezentare|Ajutor și ghid de joc
ru|Разгребайте сено руками и подбирайте найденные иглы.|Продайте сено и купите на рынке инструменты получше и новые машины.|Следуйте цели этапа вверху экрана. «Продолжить игру» загрузит сохранение.|Подарки в LIVE Studio могут убрать сено, наполнить стог или помешать поиску.|Нажмите P, чтобы имитировать подарок. Нажмите F8, чтобы выбрать подарок для проверки.|Найдите иглы и отнесите их на стенд коллекции.|Восстановите стог, когда захотите начать поиск заново.|Назад к обзору|Помощь и руководство
sv|Gräv med händerna och plocka upp nålarna du hittar.|Sälj hö och köp bättre verktyg och maskiner på marknaden.|Följ delmålet högst upp. ”Fortsätt spela” laddar ditt sparade spel.|Gåvor från LIVE Studio kan ta bort hö, fylla på stacken eller störa grävandet.|Tryck på P för att simulera en gåva. Tryck på F8 för att välja en gåva att testa.|Hitta nålar och ta dem till samlingstavlan.|Återställ höstacken när du vill söka igen.|Tillbaka till översikten|Hjälp och spelguide
th|ใช้มือคุ้ยกองหญ้าแล้วเก็บเข็มที่พบ|ขายหญ้าแห้งแล้วซื้อเครื่องมือและเครื่องจักรที่ดีขึ้นที่ตลาด|ทำตามเป้าหมายที่ด้านบน เลือกเล่นต่อเพื่อกลับไปเล่นเกมที่บันทึกไว้|ของขวัญจาก LIVE Studio อาจช่วยเคลียร์หญ้า เติมหญ้าในกอง หรือขัดขวางการขุด|กด P เพื่อจำลองของขวัญ กด F8 เพื่อเลือกของขวัญที่จะทดสอบ|หาเข็มแล้วนำไปที่กระดานสะสม|รีเซ็ตกองหญ้าเมื่อต้องการค้นหาใหม่|กลับไปที่ภาพรวม|ความช่วยเหลือและคู่มือการเล่น
tr|Elinle kaz ve bulduğun iğneleri topla.|Kuru otu sat, ardından pazardan daha iyi aletler ve makineler al.|Ekranın üstündeki aşama hedefini izle. “Oyuna devam et” kayıtlı oyununu açar.|LIVE Studio hediyeleri otu temizleyebilir, yığını yeniden doldurabilir veya kazmanı engelleyebilir.|Hediye simülasyonu için P tuşuna bas. Denemek istediğin hediyeyi F8 ile seç.|İğneleri bul ve koleksiyon panosuna götür.|Yeniden aramak istediğinde yığını sıfırla.|Genel bakışa dön|Yardım ve oyun rehberi
uk|Розгрібайте сіно руками й підбирайте знайдені голки.|Продайте сіно та придбайте на ринку кращі інструменти й машини.|Виконуйте ціль етапу у верхній частині екрана. «Продовжити гру» завантажить збереження.|Подарунки з LIVE Studio можуть прибирати сіно, наповнювати стіг або заважати пошукам.|Натисніть P, щоб імітувати подарунок. Натисніть F8, щоб вибрати подарунок для перевірки.|Знайдіть голки й віднесіть їх до дошки колекції.|Відновіть стіг, коли захочете шукати знову.|Назад до огляду|Довідка й посібник
vi|Bới bằng tay và nhặt những chiếc kim bạn tìm thấy.|Bán cỏ khô rồi mua dụng cụ và máy móc tốt hơn ở chợ.|Làm theo mục tiêu ở phía trên. Chọn “Tiếp tục chơi” để mở ván đã lưu.|Quà từ LIVE Studio có thể dọn cỏ, bổ sung cỏ vào đống hoặc cản trở việc đào bới.|Nhấn P để mô phỏng quà tặng. Nhấn F8 để chọn quà muốn thử.|Tìm kim rồi mang chúng đến bảng sưu tập.|Đặt lại đống cỏ khi muốn tìm lại từ đầu.|Quay về phần tổng quan|Trợ giúp và hướng dẫn chơi
zh-Hans|先用手扒开干草，发现针就把它拾起来。|卖干草赚钱，到集市升级工具和机器。|按顶部里程碑推进。继续游戏会读取自动存档。|通过 LIVE Studio 开播时，观众送礼可清草、补草或干扰挖掘。|按 P 模拟随机送礼。按 F8 打开面板，选择要测试的礼物。|找到针后送到针收藏板。|想再找一轮时，可以重置草堆。|返回概览|帮助与玩法
zh-Hant|先用手撥開乾草，找到針就把它撿起來。|賣掉乾草賺錢，再到市集買更好的工具和機器。|依照畫面上方的里程碑推進。選擇「繼續遊戲」會載入存檔。|透過 LIVE Studio 直播時，觀眾送禮可以清理乾草、補充草堆或干擾挖掘。|按 P 模擬送出禮物。按 F8 選擇要測試的禮物。|找到針後，把它們帶到收藏板。|想再找一輪時，可以重設草堆。|返回總覽|說明與玩法";

        private const string Copy = @"New game|لعبة جديدة|Yeni oyun|ဂိမ်းအသစ်|משחק חדש|Nova igra
Continue game|متابعة اللعب|Oyuna davam et|ဆက်ကစားရန်|המשך משחק|Nastavi igru
Load game|تحميل لعبة|Oyunu yüklə|ဂိမ်းဖွင့်ရန်|טען משחק|Učitaj igru
Settings|الإعدادات|Parametrlər|ဆက်တင်များ|הגדרות|Postavke
Quit|خروج|Çıxış|ထွက်ရန်|יציאה|Izlaz
Needle journal|سجل الإبر|İynə kataloqu|အပ်စုစည်းမှု|קטלוג המחטים|Katalog igala
Asset Credits|شكر صانعي الموارد|Resurs müəllifləri|ဂိမ်းအရင်းအမြစ် ဖန်တီးသူများ|קרדיטים ליוצרי הנכסים|Zasluge za resurse
Language|اللغة|Dil|ဘာသာစကား|שפה|Jezik
General|عام|Ümumi|အထွေထွေ|כללי|Općenito
Audio|الصوت|Səs|အသံ|שמע|Zvuk
Video|الفيديو|Video|ရုပ်ထွက်|וידאו|Video
Graphics|الرسومات|Qrafika|ဂရပ်ဖစ်|גרפיקה|Grafika
Controls|التحكم|İdarəetmə|ထိန်းချုပ်မှု|פקדים|Kontrole
Keyboard and mouse|لوحة المفاتيح والفأرة|Klaviatura və siçan|ကီးဘုတ်နှင့် မောက်စ်|מקלדת ועכבר|Tipkovnica i miš
Controller|وحدة التحكم|Oyun pultu|ဂိမ်းထိန်းချုပ်ကိရိယာ|בקר משחק|Kontroler
Apply|تطبيق|Tətbiq et|အသုံးချရန်|החל|Primijeni
Cancel|إلغاء|Ləğv et|ပယ်ဖျက်ရန်|ביטול|Odustani
Back|رجوع|Geri|နောက်သို့|חזרה|Natrag
Close|إغلاق|Bağla|ပိတ်ရန်|סגירה|Zatvori
Reset to defaults|استعادة الإعدادات الافتراضية|Standart parametrləri bərpa et|မူလဆက်တင်များ ပြန်ထားရန်|שחזר ברירות מחדל|Vrati zadane postavke
On|تشغيل|Aktiv|ဖွင့်|פועל|Uključeno
Off|إيقاف|Söndürülüb|ပိတ်|כבוי|Isključeno
Yes|نعم|Bəli|ဟုတ်ကဲ့|כן|Da
No|لا|Xeyr|မဟုတ်ပါ|לא|Ne
Start|ابدأ|Başla|စတင်ရန်|התחל|Započni
Play|العب|Oyna|ကစားရန်|שחק|Igraj
Campaign|الحملة|Kampaniya|ဇာတ်လမ်းမုဒ်|מערכה|Kampanja
Free Play|اللعب الحر|Sərbəst oyun|လွတ်လပ်စွာ ကစားရန်|משחק חופשי|Slobodna igra
Mode|النمط|Rejim|ကစားပုံ|מצב|Način igre
Map|الخريطة|Xəritə|မြေပုံ|מפה|Karta
Haystack|كومة قش|Ot tayası|မြက်ခြောက်ပုံ|ערמת חציר|Plast sijena
Needle in a Haystack|إبرة في كومة قش|Ot tayasında iynə|မြက်ခြောက်ပုံထဲက အပ်|מחט בערמת חציר|Igla u plastu sijena
Streamer Mode|نمط البث|Yayımçı rejimi|တိုက်ရိုက်ထုတ်လွှင့်မှုမုဒ်|מצב שידור|Način za streamere
Resume|متابعة|Davam et|ဆက်ကစားရန်|המשך|Nastavi
Pause|إيقاف مؤقت|Fasilə|ခေတ္တရပ်ရန်|השהיה|Pauza
Paused|متوقف مؤقتًا|Fasilə verilib|ခေတ္တရပ်ထားသည်|מושהה|Pauzirano
Main menu|القائمة الرئيسية|Əsas menyu|ပင်မမီနူး|תפריט ראשי|Glavni izbornik
Return to main menu|العودة إلى القائمة الرئيسية|Əsas menyuya qayıt|ပင်မမီနူးသို့ ပြန်ရန်|חזור לתפריט הראשי|Povratak u glavni izbornik
Loading|جارٍ التحميل|Yüklənir|ဖွင့်နေသည်|טוען|Učitavanje
Loading...|جارٍ التحميل…|Yüklənir…|ဖွင့်နေသည်…|טוען…|Učitavanje…
Equipment|المعدات|Avadanlıq|ကိရိယာများ|ציוד|Oprema
Equipment shop|متجر المعدات|Avadanlıq mağazası|ကိရိယာဆိုင်|חנות ציוד|Trgovina opremom
Shop|المتجر|Mağaza|ဆိုင်|חנות|Trgovina
Buy|شراء|Al|ဝယ်ရန်|קנה|Kupi
Pick up|التقط|Götür|ကောက်ယူရန်|הרם|Podigni
Needle|إبرة|İynə|အပ်|מחט|Igla
Hay|قش|Quru ot|မြက်ခြောက်|חציר|Sijeno
Hay remaining|القش المتبقي|Qalan quru ot|ကျန်မြက်ခြောက်|חציר שנותר|Preostalo sijeno
Cash|النقود|Pul|ငွေ|כסף|Novac
Master volume|مستوى الصوت العام|Ümumi səs səviyyəsi|စုစုပေါင်း အသံအတိုးအကျယ်|עוצמת שמע כללית|Glavna glasnoća
Music volume|مستوى صوت الموسيقى|Musiqinin səs səviyyəsi|တေးဂီတ အသံအတိုးအကျယ်|עוצמת המוזיקה|Glasnoća glazbe
Sound effects volume|مستوى صوت المؤثرات|Səs effektlərinin səviyyəsi|အသံအထူးပြုလုပ်ချက် အတိုးအကျယ်|עוצמת האפקטים|Glasnoća zvučnih efekata
Fullscreen|ملء الشاشة|Tam ekran|မျက်နှာပြင်အပြည့်|מסך מלא|Cijeli zaslon
Resolution|دقة العرض|Ekran ayırdetməsi|မျက်နှာပြင် ကြည်လင်ပြတ်သားမှု|רזולוציה|Razlučivost
Brightness|السطوع|Parlaqlıq|အလင်းအမှောင်|בהירות|Svjetlina
Confirm|تأكيد|Təsdiqlə|အတည်ပြုရန်|אישור|Potvrdi
Select|اختر|Seç|ရွေးရန်|בחר|Odaberi
Join|انضم|Qoşul|ပါဝင်ရန်|הצטרף|Pridruži se
Leaderboards|لوحات الصدارة|Liderlər cədvəli|အဆင့်ဇယားများ|טבלאות מובילים|Ljestvice
Find the needle|اعثر على الإبرة|İynəni tap|အပ်ကို ရှာပါ|מצא את המחט|Pronađi iglu
TikTok session ended. Restart the game from TikTok LIVE Studio.|انتهت جلسة البث. شغّل اللعبة مجددًا من استوديو البث.|TikTok sessiyası bitdi. Oyunu TikTok LIVE Studio-dan yenidən başladın.|TikTok ချိတ်ဆက်မှု ပြီးဆုံးပါပြီ။ TikTok LIVE Studio မှ ဂိမ်းကို ပြန်ဖွင့်ပါ။|החיבור הסתיים. הפעילו שוב את המשחק מאולפן השידור.|TikTok sesija je završila. Ponovno pokrenite igru iz TikTok LIVE Studija.
Screen shake|اهتزاز الشاشة|Ekran titrəməsi|မျက်နှာပြင် တုန်ခါမှု|רעידת מסך|Tresenje zaslona
Player outlines|حدود اللاعبين|Oyunçu konturları|ကစားသမား အနားသတ်|קווי מתאר לשחקנים|Obrisi igrača
Hay outline|حدود القش|Quru ot konturu|မြက်ခြောက် အနားသတ်|קו מתאר לחציר|Obris sijena
Gameplay tips|نصائح اللعب|Oyun məsləhətləri|ကစားနည်း အကြံပြုချက်များ|טיפים למשחק|Savjeti za igru
HUD scale|حجم واجهة اللعب|Oyun interfeysinin ölçüsü|ကစားမျက်နှာပြင် အရွယ်အစား|גודל ממשק המשחק|Veličina sučelja
Auto sprint|الركض التلقائي|Avtomatik qaçış|အလိုအလျောက် ပြေးခြင်း|ריצה אוטומטית|Automatsko trčanje
Debug stats|إحصاءات التصحيح|Sazlama statistikası|ချို့ယွင်းချက် စစ်ဆေးမှု စာရင်း|נתוני ניפוי שגיאות|Statistika otklanjanja pogrešaka
Airstrike siren|صافرة الغارة الجوية|Hava hücumu sireni|လေကြောင်းတိုက်ခိုက်မှု ဥဩသံ|צופר תקיפה אווירית|Sirena za zračni napad
Hide nametags|إخفاء الأسماء|Adları gizlət|အမည်များ ဝှက်ရန်|הסתר שמות|Sakrij oznake imena
Sound|الصوت|Səs|အသံ|שמע|Zvuk
Keyboard|لوحة المفاتيح|Klaviatura|ကီးဘုတ်|מקלדת|Tipkovnica
Master|عام|Ümumi|စုစုပေါင်း|כללי|Glavno
Music|الموسيقى|Musiqi|တေးဂီတ|מוזיקה|Glazba
Sound effects|المؤثرات الصوتية|Səs effektləri|အသံအထူးပြုလုပ်ချက်များ|אפקטים קוליים|Zvučni efekti
Quality preset|إعداد الجودة|Keyfiyyət profili|အသင့်သတ်မှတ်ထားသော အရည်အသွေး|הגדרת איכות|Predložak kvalitete
Render scale|مقياس التصيير|Görüntü miqyası|ရုပ်ပုံဖော်မှု စကေး|קנה מידה לעיבוד תמונה|Skala iscrtavanja
Shadows|الظلال|Kölgələr|အရိပ်များ|צללים|Sjene
Shadow resolution|دقة الظلال|Kölgə ayırdetməsi|အရိပ် ကြည်လင်ပြတ်သားမှု|רזולוציית צללים|Razlučivost sjena
Texture quality|جودة الخامات|Tekstura keyfiyyəti|မျက်နှာပြင်ပုံစံ အရည်အသွေး|איכות טקסטורות|Kvaliteta tekstura
Anti-aliasing|تنعيم الحواف|Kənarların hamarlanması|ပုံအနားသတ် ချောမွေ့မှု|החלקת קצוות|Zaglađivanje rubova
Bloom|توهج الإضاءة|İşıq parıltısı|အလင်းရောင် ဖြာထွက်မှု|זוהר תאורה|Sjaj
Motion blur|ضبابية الحركة|Hərəkət bulanıqlığı|လှုပ်ရှားမှု မှုန်ဝါးခြင်း|טשטוש תנועה|Zamućenje pokreta
Reduced motion|تقليل الحركة|Azaldılmış hərəkət|လှုပ်ရှားမှု လျှော့ရန်|הפחתת תנועה|Smanjeno kretanje
Reduced particles|تقليل الجسيمات|Azaldılmış hissəciklər|အမှုန်များ လျှော့ရန်|הפחתת חלקיקים|Manje čestica
Window mode|وضع النافذة|Pəncərə rejimi|ဝင်းဒိုးမုဒ်|מצב חלון|Način prikaza
Frame cap|حد معدل الإطارات|Kadr tezliyi həddi|ဖရိမ်နှုန်း ကန့်သတ်ချက်|מגבלת קצב תמונה|Ograničenje broja sličica
Unlimited|بلا حد|Limitsiz|အကန့်အသတ်မရှိ|ללא הגבלה|Neograničeno
Field of view|مجال الرؤية|Görüş sahəsi|မြင်ကွင်းအကျယ်|שדה ראייה|Vidno polje
Mouse sensitivity|حساسية الفأرة|Siçan həssaslığı|မောက်စ် တုံ့ပြန်မှုနှုန်း|רגישות עכבר|Osjetljivost miša
Invert mouse look|عكس اتجاه النظر بالفأرة|Siçan baxışını tərsinə çevir|မောက်စ် ကြည့်ရှုရာဦးတည်ချက် ပြောင်းပြန်|הפוך כיוון מבט בעכבר|Obrni pogled mišem
Controller look sensitivity|حساسية النظر بوحدة التحكم|Pultun baxış həssaslığı|ဂိမ်းထိန်းချုပ်ကိရိယာ ကြည့်ရှုမှု တုံ့ပြန်နှုန်း|רגישות מבט בבקר|Osjetljivost pogleda kontrolerom
Controller deadzone|المنطقة الميتة بوحدة التحكم|Pultun ölü zonası|ဂိမ်းထိန်းချုပ်ကိရိယာ မတုံ့ပြန်သည့် အပိုင်း|אזור מת בבקר|Mrtva zona kontrolera
Invert controller look|عكس اتجاه النظر بوحدة التحكم|Pultun baxışını tərsinə çevir|ဂိမ်းထိန်းချုပ်ကိရိယာ ကြည့်ရှုရာဦးတည်ချက် ပြောင်းပြန်|הפוך כיוון מבט בבקר|Obrni pogled kontrolerom
Controller rumble|اهتزاز وحدة التحكم|Pultun titrəməsi|ဂိမ်းထိန်းချုပ်ကိရိယာ တုန်ခါမှု|רטט בקר|Vibracija kontrolera
Rumble strength|شدة الاهتزاز|Titrəmə gücü|တုန်ခါမှုပြင်းအား|עוצמת הרטט|Jačina vibracije
Reset all controls|إعادة ضبط جميع عناصر التحكم|Bütün idarəetməni sıfırla|ထိန်းချုပ်မှုအားလုံး မူလအတိုင်း ပြန်ထားရန်|אפס את כל הפקדים|Vrati sve kontrole
Low|منخفض|Aşağı|နိမ့်|נמוך|Nisko
Medium|متوسط|Orta|အလယ်အလတ်|בינוני|Srednje
High|مرتفع|Yüksək|မြင့်|גבוה|Visoko
Very high|مرتفع جدًا|Çox yüksək|အလွန်မြင့်|גבוה מאוד|Vrlo visoko
Full|كامل|Tam|အပြည့်|מלא|Puna
Half|نصف|Yarı|တစ်ဝက်|חצי|Polovica
Quarter|ربع|Dörddə bir|လေးပုံတစ်ပုံ|רבע|Četvrtina
Eighth|ثمن|Səkkizdə bir|ရှစ်ပုံတစ်ပုံ|שמינית|Osmina
Respawn|إعادة الظهور|Yenidən doğul|ပြန်ပေါ်ရန်|הופע מחדש|Ponovno se pojavi
Leave|غادر|Ayrıl|ထွက်ရန်|עזוב|Napusti";
    }
}
