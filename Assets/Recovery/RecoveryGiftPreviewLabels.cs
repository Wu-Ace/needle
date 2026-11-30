public static class RecoveryGiftPreviewLabels
{
    private static string cachedCode;
    private static string[] labels;

    public static string Get(int index)
    {
        var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
        var code = locale != null ? locale.Identifier.Code : NeedleInAHaystack.GameLocalization.CurrentCode;
        if (labels == null || code != cachedCode)
        {
            cachedCode = code;
            labels = ForLanguage((code ?? "en").ToLowerInvariant());
        }
        return labels[index];
    }

    internal static string[] ForLanguage(string code)
    {
        switch (code)
        {
            case "bg": return new[] { "Затвори [F8]", "NEEDLE — Преглед на подаръците", "Симулирай случаен подарък [P]", "Стартирай локален тест" };
            case "cs": return new[] { "Zavřít [F8]", "NEEDLE — Náhled dárků", "Simulovat náhodný dárek [P]", "Spustit místní test" };
            case "da": return new[] { "Luk [F8]", "NEEDLE — Forhåndsvisning af gaver", "Simuler en tilfældig gave [P]", "Start lokal test" };
            case "de": return new[] { "Schließen [F8]", "NEEDLE — Geschenkvorschau", "Zufälliges Geschenk simulieren [P]", "Lokalen Test starten" };
            case "el": return new[] { "Κλείσιμο [F8]", "NEEDLE — Προεπισκόπηση δώρων", "Προσομοίωση τυχαίου δώρου [P]", "Έναρξη τοπικής δοκιμής" };
            case "es-419":
            case "es": return new[] { "Cerrar [F8]", "NEEDLE — Vista previa de regalos", "Simular un regalo aleatorio [P]", "Iniciar prueba local" };
            case "fi": return new[] { "Sulje [F8]", "NEEDLE — Lahjojen esikatselu", "Simuloi satunnainen lahja [P]", "Aloita paikallinen testi" };
            case "fr": return new[] { "Fermer [F8]", "NEEDLE — Aperçu des cadeaux", "Simuler un cadeau aléatoire [P]", "Lancer le test local" };
            case "hu": return new[] { "Bezárás [F8]", "NEEDLE — Ajándékok előnézete", "Véletlen ajándék szimulálása [P]", "Helyi teszt indítása" };
            case "id": return new[] { "Tutup [F8]", "NEEDLE — Pratinjau hadiah", "Simulasikan hadiah acak [P]", "Mulai uji lokal" };
            case "it": return new[] { "Chiudi [F8]", "NEEDLE — Anteprima regali", "Simula un regalo casuale [P]", "Avvia test locale" };
            case "ja": return new[] { "閉じる [F8]", "NEEDLE — ギフトのプレビュー", "ランダムなギフトをテスト [P]", "ローカルテストを開始" };
            case "ko": return new[] { "닫기 [F8]", "NEEDLE — 선물 미리보기", "무작위 선물 테스트 [P]", "로컬 테스트 시작" };
            case "ms": return new[] { "Tutup [F8]", "NEEDLE — Pratonton hadiah", "Simulasikan hadiah rawak [P]", "Mulakan ujian setempat" };
            case "nl": return new[] { "Sluiten [F8]", "NEEDLE — Cadeauvoorbeeld", "Willekeurig cadeau simuleren [P]", "Lokale test starten" };
            case "no": return new[] { "Lukk [F8]", "NEEDLE — Forhåndsvisning av gaver", "Simuler en tilfeldig gave [P]", "Start lokal test" };
            case "pl": return new[] { "Zamknij [F8]", "NEEDLE — Podgląd prezentów", "Symuluj losowy prezent [P]", "Uruchom test lokalny" };
            case "pt-br":
            case "pt": return new[] { "Fechar [F8]", "NEEDLE — Prévia de presentes", "Simular um presente aleatório [P]", "Iniciar teste local" };
            case "pt-pt": return new[] { "Fechar [F8]", "NEEDLE — Pré-visualização de presentes", "Simular um presente aleatório [P]", "Iniciar teste local" };
            case "ro": return new[] { "Închide [F8]", "NEEDLE — Previzualizare cadouri", "Simulează un cadou aleatoriu [P]", "Pornește testul local" };
            case "ru": return new[] { "Закрыть [F8]", "NEEDLE — Предпросмотр подарков", "Проверить случайный подарок [P]", "Запустить локальный тест" };
            case "sv": return new[] { "Stäng [F8]", "NEEDLE — Förhandsvisning av gåvor", "Simulera en slumpmässig gåva [P]", "Starta lokalt test" };
            case "th": return new[] { "ปิด [F8]", "NEEDLE — ตัวอย่างของขวัญ", "จำลองของขวัญแบบสุ่ม [P]", "เริ่มทดสอบในเครื่อง" };
            case "tr": return new[] { "Kapat [F8]", "NEEDLE — Hediye önizlemesi", "Rastgele hediye simülasyonu [P]", "Yerel testi başlat" };
            case "uk": return new[] { "Закрити [F8]", "NEEDLE — Попередній перегляд подарунків", "Змоделювати випадковий подарунок [P]", "Почати локальний тест" };
            case "vi": return new[] { "Đóng [F8]", "NEEDLE — Xem trước quà tặng", "Mô phỏng quà ngẫu nhiên [P]", "Bắt đầu kiểm thử cục bộ" };
            case "zh-hans": return new[] { "关闭 [F8]", "NEEDLE — 礼物预览", "模拟随机观众礼物 [P]", "启动本地测试" };
            case "zh-hant": return new[] { "關閉 [F8]", "NEEDLE — 禮物預覽", "模擬隨機觀眾禮物 [P]", "啟動本機測試" };
            default: return new[] { "Close [F8]", "NEEDLE — gift sender preview", "Simulate random viewer gift [P]", "Start isolated local original run" };
        }
    }
}
