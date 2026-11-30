using System;
using System.Collections.Generic;
using NeedleInAHaystack;
public static class RecoveryPlayerLocale {
 static readonly Dictionary<string,string[]> Warnings=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase) 
    {
        {"zh-Hans",new[]{"空袭来袭！","炸弹烫手！快扔出去！","蜂群来了！快跑！"}},
        {"zh-Hant",new[]{"空襲來了！","炸彈燙手！快丟出去！","蜂群來了！快跑！"}},
        {"ja",new[]{"空襲が来る！","爆弾だ！投げて！","ハチだ！逃げて！"}},
        {"ko",new[]{"공습 경보!","폭탄이다! 던져!","벌 떼다! 도망쳐!"}},
        {"fr",new[]{"Raid aérien en approche !","Une bombe ! Lance-la !","Des abeilles ! Cours !"}},
        {"de",new[]{"Luftangriff im Anflug!","Eine Bombe! Wirf sie weg!","Bienen! Lauf!"}},
        {"es",new[]{"¡Ataque aéreo en camino!","¡Una bomba! ¡Lánzala!","¡Abejas! ¡Corre!"}},
        {"es-419",new[]{"¡Se acerca un ataque aéreo!","¡Una bomba! ¡Lánzala!","¡Abejas! ¡Corre!"}},
        {"pt-BR",new[]{"Ataque aéreo a caminho!","Uma bomba! Jogue longe!","Abelhas! Corra!"}},
        {"pt-PT",new[]{"Ataque aéreo a caminho!","Uma bomba! Atira-a!","Abelhas! Corre!"}},
        {"ru",new[]{"Воздушная атака!","Бомба! Бросай!","Пчёлы! Беги!"}},
        {"uk",new[]{"Повітряна атака!","Бомба! Кидай!","Бджоли! Тікай!"}},
        {"pl",new[]{"Nadchodzi nalot!","Bomba! Rzuć ją!","Pszczoły! Uciekaj!"}},
        {"tr",new[]{"Hava saldırısı geliyor!","Bomba! Fırlat!","Arılar! Kaç!"}},
        {"it",new[]{"Attacco aereo in arrivo!","Una bomba! Lanciala!","Api! Scappa!"}},
        {"th",new[]{"ระวังการโจมตีทางอากาศ!","ระเบิด! โยนทิ้งเร็ว!","ฝูงผึ้ง! วิ่งเร็ว!"}},
        {"cs",new[]{"Blíží se nálet!","Bomba! Odhoď ji!","Včely! Utíkej!"}},
        {"hu",new[]{"Légitámadás közeleg!","Bomba! Dobd el!","Méhek! Fuss!"}},
        {"nl",new[]{"Luchtaanval op komst!","Een bom! Gooi hem weg!","Bijen! Rennen!"}},
        {"vi",new[]{"Sắp có không kích!","Bom! Ném đi!","Ong! Chạy mau!"}},
        {"da",new[]{"Luftangreb på vej!","En bombe! Kast den!","Bier! Løb!"}},
        {"no",new[]{"Flyangrep på vei!","En bombe! Kast den!","Bier! Løp!"}},
        {"sv",new[]{"Flyganfall på väg!","En bomb! Kasta den!","Bin! Spring!"}},
        {"fi",new[]{"Ilmaisku tulossa!","Pommi! Heitä se!","Mehiläisiä! Juokse!"}},
        {"ro",new[]{"Vine un atac aerian!","O bombă! Arunc-o!","Albine! Fugi!"}},
        {"bg",new[]{"Идва въздушен удар!","Бомба! Хвърли я!","Пчели! Бягай!"}},
        {"el",new[]{"Έρχεται αεροπορική επιδρομή!","Βόμβα! Πέτα την!","Μέλισσες! Τρέξε!"}},
        {"id",new[]{"Serangan udara mendekat!","Bom! Lemparkan!","Lebah! Lari!"}},
        {"ms",new[]{"Serangan udara menghampiri!","Bom! Baling!","Lebah! Lari!"}},
        {"ar",new[]{"غارة جوية قادمة!","قنبلة! ارمها!","نحل! اهرب!"}},
        {"az",new[]{"Hava hücumu yaxınlaşır!","Bomba! Tulla!","Arılar! Qaç!"}},
        {"my",new[]{"လေကြောင်းတိုက်ခိုက်မှု လာနေပြီ!","ဗုံး! လွှင့်ပစ်လိုက်!","ပျားတွေ! ပြေး!"}},
        {"he",new[]{"תקיפה אווירית מתקרבת!","פצצה! לזרוק מהר!","דבורים! לברוח!"}},
        {"hr",new[]{"Stiže zračni napad!","Bomba! Baci je!","Pčele! Bježi!"}}
    };
 static string lastCode;
 static string[] labels;
 static string[] Labels(string code){switch(code){
case "ar": return new[]{"متابعة اللعبة","سجل الإبر","اكتمل الإصلاح","المهمة التالية"};
case "he": return new[]{"המשך המשחק","יומן המחטים","התיקון הושלם","המשימה הבאה"};
case "hr": return new[]{"Nastavi igru","Dnevnik igala","Popravak dovršen","Sljedeći zadatak"};
case "az": return new[]{"Oyuna davam et","İynə gündəliyi","Təmir tamamlandı","Növbəti tapşırıq"};
case "my": return new[]{"ဂိမ်းဆက်ကစားရန်","အပ်မှတ်တမ်း","ပြုပြင်ပြီးပါပြီ","နောက်အလုပ်"};
case "bg": return new[]{"Продължи","Игли","Ремонтът завърши","Следваща задача"};
case "cs": return new[]{"Pokračovat","Přehled jehel","Oprava dokončena","Další úkol"};
case "da": return new[]{"Fortsæt","Nålebog","Reparation fuldført","Næste opgave"};
case "de": return new[]{"Fortsetzen","Nadelbuch","Reparatur abgeschlossen","Nächster Auftrag"};
case "el": return new[]{"Συνέχεια","Βελόνες","Η επισκευή ολοκληρώθηκε","Επόμενη εργασία"};
case "es-419":
case "es": return new[]{"Continuar","Agujas","Reparación completada","Siguiente encargo"};
case "fi": return new[]{"Jatka","Neulakokoelma","Korjaus valmis","Seuraava tehtävä"};
case "fr": return new[]{"Continuer","Aiguilles","Réparation terminée","Mission suivante"};
case "hu": return new[]{"Folytatás","Tűgyűjtemény","Javítás kész","Következő feladat"};
case "id": return new[]{"Lanjutkan","Koleksi jarum","Perbaikan selesai","Tugas berikutnya"};
case "it": return new[]{"Continua","Aghi","Riparazione completata","Prossimo incarico"};
case "ja": return new[]{"つづきから","針図鑑","修理完了","次の仕事"};
case "ko": return new[]{"이어하기","바늘 도감","수리 완료","다음 작업"};
case "ms": return new[]{"Teruskan","Koleksi jarum","Pembaikan selesai","Tugas seterusnya"};
case "nl": return new[]{"Doorgaan","Naaldenboek","Reparatie voltooid","Volgende klus"};
case "no": return new[]{"Fortsett","Nålebok","Reparasjon fullført","Neste oppdrag"};
case "pl": return new[]{"Kontynuuj","Katalog igieł","Naprawa ukończona","Następne zadanie"};
case "pt-br":
case "pt": return new[]{"Continuar","Agulhas","Reparo concluído","Próxima tarefa"};
case "pt-pt": return new[]{"Continuar","Agulhas","Reparação concluída","Próxima tarefa"};
case "ro": return new[]{"Continuă","Colecție de ace","Reparație finalizată","Sarcina următoare"};
case "ru": return new[]{"Продолжить","Каталог игл","Ремонт завершён","Следующее задание"};
case "sv": return new[]{"Fortsätt","Nålsamling","Reparation klar","Nästa uppdrag"};
case "th": return new[]{"เล่นต่อ","สมุดสะสมเข็ม","ซ่อมเสร็จแล้ว","งานถัดไป"};
case "tr": return new[]{"Devam et","İğneler","Onarım tamamlandı","Sonraki görev"};
case "uk": return new[]{"Продовжити","Каталог голок","Ремонт завершено","Наступне завдання"};
case "vi": return new[]{"Chơi tiếp","Bộ sưu tập kim","Đã sửa xong","Nhiệm vụ tiếp theo"};
case "zh-hans": return new[]{"继续游戏","针图鉴","修复完成","下一项任务"};
case "zh-hant": return new[]{"繼續遊戲","針圖鑑","修復完成","下一項任務"};
 default:return null;}}
 public static string TranslateKnown(string value){
 if(string.IsNullOrEmpty(value))return null;
 string code=GameLocalization.CurrentCode;
 if(code!=lastCode){lastCode=code;labels=Labels((code??"en").ToLowerInvariant());}
 if(labels==null)return null;
 if(value.Equals("Continue game",StringComparison.OrdinalIgnoreCase))return labels[0];
 if(value.Equals("Needle journal",StringComparison.OrdinalIgnoreCase))return labels[1];
 if(value.StartsWith("Needle journal ",StringComparison.OrdinalIgnoreCase))return labels[1]+value.Substring(14);
 if(value.Equals("Repair complete",StringComparison.OrdinalIgnoreCase))return labels[2];
 if(value.Equals("Next job",StringComparison.OrdinalIgnoreCase))return labels[3];
 return null;}
 public static string Credits(string original){switch((GameLocalization.CurrentCode??"en").ToLowerInvariant()){
case "en": return "Asset Credits";
case "ar": return "شكر لمساهمي الأصول";
case "he": return "קרדיטים לנכסי המשחק";
case "hr": return "Zasluge za resurse";
case "az": return "Resurs müəllifləri";
case "my": return "ဂိမ်းအရင်းအမြစ် ဖန်တီးသူများ";
case "zh-hans": return "素材鸣谢";
case "zh-hant": return "素材鳴謝";
case "ja": return "素材クレジット";
case "ko": return "에셋 크레딧";
case "ru": return "Авторы ресурсов";
case "es": return "Créditos de recursos";
case "es-419": return "Créditos de recursos";
case "pt-br": return "Créditos de recursos";
case "pt-pt": return "Créditos de recursos";
case "de": return "Asset-Nachweise";
case "fr": return "Crédits des ressources";
case "pl": return "Autorzy zasobów";
case "tr": return "Varlık kredileri";
case "uk": return "Автори ресурсів";
case "it": return "Crediti delle risorse";
case "th": return "เครดิตแอสเซต";
case "cs": return "Autoři zdrojů";
case "hu": return "Eszközök készítői";
case "nl": return "Credits voor assets";
case "vi": return "Ghi công tài nguyên";
case "da": return "Kreditering af aktiver";
case "no": return "Ressurskreditering";
case "sv": return "Resurskreditering";
case "fi": return "Resurssien tekijät";
case "ro": return "Credite pentru resurse";
case "bg": return "Автори на ресурси";
case "el": return "Δημιουργοί πόρων";
case "id": return "Kredit aset";
case "ms": return "Kredit aset"; default:return original;}}
 public static string Warning(string value){
 if(value==null || !Warnings.TryGetValue(GameLocalization.CurrentCode??"en",out var words))return value;
 if(value=="AIRSTRIKE INBOUND!")return words[0];
 if(value.StartsWith("HOT POTATO!",StringComparison.Ordinal) && value.EndsWith("THROW IT!",StringComparison.Ordinal))return words[1];
 if(value.StartsWith("BEES!",StringComparison.Ordinal) && value.EndsWith("RUN!",StringComparison.Ordinal))return words[2];
 return value;}
}
