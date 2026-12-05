# Okul Zili

Windows'ta sürekli çalışan, bilgisayar açılınca arka planda (sistem tepsisinde) kendiliğinden başlayan okul zili programı. Tek dosya: `OkulZili.exe`. .NET Framework 4.8 kullanır (Windows 10/11'de hazır gelir, ek kurulum gerekmez).

## Kurulum
1. `OkulZili.exe` dosyasını kalıcı bir klasöre koyun, örneğin `C:\OkulZili`. (Sonradan taşırsanız bir kez çalıştırın; otomatik başlatma yolu kendini günceller.)
2. Bir kez çalıştırın. Program ayarlarını `%AppData%\OkulZili` klasörüne yazar ve Windows açılışında kendiliğinden tepside başlayacak şekilde kaydolur (yönetici izni gerekmez).
3. İlk açılışta örnek bir "Hafta İçi" programı (08:30 başlangıç, 40 dk ders, 10 dk teneffüs, 10 ders; son ders 16:00-16:40) Pazartesi-Cuma günlerine atanır.

## Özellikler
- Sistem tepsisinde çalışır; pencerenin X düğmesi programı kapatmaz, tepsiye gizler. Tepsi simgesine çift tıklayınca pencere açılır.
- Tepsi menüsü: Göster, Zilleri Sustur/Aç, Şimdi Çal (Öğrenci / Öğretmen / Çıkış), Çıkış.
- Sekmeler: **Bugün** (saat, sıradaki zil ve geri sayım, bugünün listesi), **Programlar**, **Haftalık Plan**, **Ayarlar**.
- Her zil için üç tür vardır: Öğrenci zili (ders başından önce), Öğretmen zili (ders başı), Çıkış zili (ders sonu).
- "Ders Programı Oluştur..." ile başlangıç saati, ders/teneffüs süresi, ders sayısı ve isteğe bağlı öğle arasından tüm ziller otomatik üretilir.
- Bir zilin saatini değiştirince sonraki zillerin de kaydırılması için onay sorulur (ör. bir teneffüsü uzatmak için).
- Bilgisayar uykuya geçmesin diye (ayarlardan kapatılabilir) sistem uyku engellenir; ekran yine kapanabilir.
- Her çalan zil `%AppData%\OkulZili\gunluk.txt` dosyasına yazılır (tarih saat, tür, açıklama, sonuç).
- `OkulZili.exe --tray` pencere açmadan tepside başlatır (otomatik başlatmada bu kullanılır). Program zaten çalışıyorsa ikinci kez açmak var olan pencereyi öne getirir.

## Programlama mantığı
- **Program**: adı olan bir zil listesi (ör. "Hafta İçi", "Cuma", "Cumartesi").
- **Haftalık plan**: haftanın her günü için bir program seçilir ya da "Zil yok" bırakılır. Böylece her güne ayrı program, hafta sonuna ortak program ya da Cumartesi ve Pazar'a ayrı programlar atanabilir.
- **Tatil günleri**: listedeki tarihlerde zil çalmaz.
- Bir program silinirse ona atanmış günler "Zil yok" olur.
- Bir zilin saati tam gelince çalar. Zil zamanı 90 saniyeden fazla geçmişse çalınmaz (bilgisayar uykudan uyandığında eski ziller çalmasın diye).
- Aynı anda birden çok zil düşerse (aynı saat, ya da aynı zamanlayıcı adımı) yalnızca **listedeki sonuncusu** çalınır; diğerleri günlüğe "Atlandı" diye yazılır. Aynı saatte zil tanımlarken düzenleme penceresi sizi uyarır.
- Üreteçte öğrenci zili ile bir önceki dersin çıkış zili aynı saate denk gelirse, öğrenci zili çalar.

## Ses dosyaları
- İlk açılışta üç ses programın içinden üretilip `%AppData%\OkulZili\sesler` klasörüne yazılır (`ogrenci.wav`, `ogretmen.wav`, `cikis.wav`) ve varsayılan ses olur.
- Ayarlar sekmesinden her tür için kendi WAV ya da MP3 dosyanızı seçebilirsiniz; her zile ayrıca ayrı ses atanabilir (boş = türün varsayılanı).
- Ses düzeyi ve "en fazla çalma süresi" (0 = sesin tamamı) ayarlanabilir.
- Seçilen ses dosyası bulunamazsa ya da açılamazsa varsayılan ses çalınır, günlüğe hata yazılır ve tepside uyarı balonu çıkar.

## Sorun giderme
- **SmartScreen uyarısı** ("Windows bilgisayarınızı korudu"): imzasız bir program olduğu için çıkar. "Ek bilgi" bağlantısına, sonra "Yine de çalıştır" düğmesine basın.
- **Zil çalmıyor**: Tepsi simgesinde program çalışıyor mu bakın; "Zilleri Sustur" açık olabilir; bugüne program atanmış mı, bugün tatil günü mü kontrol edin; ses düzeyini ve Windows ses çıkışını kontrol edin. Ayrıntı için Ayarlar > "Günlüğü Aç".
- **Bilgisayar kapalıysa, uykudaysa ya da program kapatılmışsa zil çalmaz.** Kapalıyken geçen ziller sonradan çalınmaz.
- Ayar dosyası bozulursa program onu `ayarlar.xml.bozuk-...` adıyla yedekler, varsayılan ayarlarla açılır ve sizi uyarır.
- Otomatik başlatmayı kapatmak için Ayarlar sekmesindeki seçeneği kaldırın.

## Geliştirme
- `src/OkulZili.Core`: platformdan bağımsız mantık (netstandard2.0). `src/OkulZili`: arayüz (net48 WinExe; Core kodu doğrudan exe'ye derlenir, yanında DLL gerekmez). `tests/OkulZili.Tests`: xUnit testleri.
- Test: `dotnet test tests/OkulZili.Tests`
- Derleme: `dotnet build src/OkulZili -c Release` → `src/OkulZili/bin/Release/net48/OkulZili.exe`
