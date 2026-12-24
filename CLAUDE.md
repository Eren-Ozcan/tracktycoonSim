# Track Tycoon Simulator

Çalışma adı geçicidir. Kodda oyun adı tek sabitte durur: `TrackTycoon.Core.GameInfo.Title`.

Yol haritası `docs/PIPELINE.md` (adım adım, her adımın "Bitti sayılır" listesi var). Kararlar
`docs/DECISIONS.md`. Bir adım bitmeden sonrakine geçilmez; her adımda önce plan, sonra kod.

## Değişmez kurallar

- Motor Unity, dil C#. Görsel stil low-poly; adım 9'a kadar yalnızca gri kutu.
- Bakış birinci şahıs. Oyuncu işleri menüden değil, eliyle yapar.
- Pist yolu gündüz değişmez. Yalnızca akşam, kapanıştan sonra değişir.
- Parçaları oyuncu taşır, döndürür ve takar. Kendiliğinden yerleşmezler.
- Akşamın süresi yoktur. Günü oyuncu bitirir.
- Pist kapalı bir tur oluşturmuyorsa gün başlatılamaz.
- Para, gün, pist ve müşteri durumunu tek yetkili sistem değiştirir. Oyuncu kodu yalnızca istek gönderir.
  Co-op bunun üstüne kurulacak.
- Oyun kuralları (para, pist bağlantısı, memnuniyet) sahneden bağımsız C# sınıflarındadır ve testleri vardır.
- Fiyat ve denge sayıları koda gömülmez, ScriptableObject'te durur.
- İstenmeyen özellik eklenmez. Kapsam dışı bir fikir varsa not olarak yazılır.

## Oyun kimliği

- Platform (öncelik sırası): STEAM (PC, Windows)
- Kitle: CAS-MID (taslak); yaş aralığı: 13+ (taslak); çocuk dahil mi (Families/COPPA): hayır; bölge/dil: global, Türkçe ve İngilizce
- Tür: MGMT, SIM; alt tür: birinci şahıs co-op işletme simülasyonu
- Referans oyunlar (3-5): karar bekliyor
- Oturum: süre 30-90 dk (taslak), el iki, bağlam oturarak, yayında izlenecek mi: karar bekliyor
- Giriş: klavye + fare; gamepad ilk sürümden sonra
- Monetizasyon: premium; loot box: hayır
- Çevrimiçi: tek kişilik çevrimdışı + 4 kişiye kadar çevrimiçi co-op (odayı kuran yönetir); hesap: Steam; bulut kayıt: karar bekliyor
- Görsel yön: stil low-poly, perspektif birinci şahıs, ton: karar bekliyor
- Hukuk kapsamı: karar bekliyor; yaş derecesi hedefi: karar bekliyor
- Onay: 2026-12-23, kullanıcı platform, satış modeli ve co-op sayısını onayladı; "taslak" ve "karar bekliyor" yazanlar açık

## Vision (summary; full text in docs/VISION.md)
Pillars, in priority order: 1) "I built this with my own hands" 2) "My track has a character, and customers
feel it" 3) "The evening is mine" 4) "Better together".
Never: building from a menu or self-placing pieces; track changes during the day; a timer on the evening;
opening the day without one closed lap; unrequested features.
Read docs/VISION.md before designing a new feature or a pillar-related change.
Stop and ask the user when a task conflicts with a firm item or the Never list.
Never edit VISION.md without the user's approval; update this summary in the same step.

## Proje düzeni

- Unity 6000.3.25f1, URP, Input System. Proje kökü bu klasör.
- `Assets/_Project/Core`: `TrackTycoon.Core`, motordan bağımsız kurallar (`noEngineReferences`). `UnityEngine` kullanılamaz.
- `Assets/_Project/Gameplay`: `TrackTycoon.Gameplay`, MonoBehaviour ve ScriptableObject; Core'a bağlı.
- `Assets/_Project/Player`: `TrackTycoon.Player`, birinci şahıs kontrol, `Builder` (oyuncunun elleri, yalnız istek gönderir), `KartRider` (karta binme), `BuildHud` ve `DayHud`; Core, Gameplay ve Input System'e bağlı.
- `Assets/_Project/Data`: denge ve fiyat ScriptableObject varlıkları.
- `Assets/_Project/Core/Track`: ızgara, parça şekilleri, `TrackValidator` (tek kapalı tur denetimi). Ölçüler `TrackGrid` içinde.
- `Assets/_Project/Gameplay/Track`: `TrackPiece` (yeri kendi yerel transform'undan okunur), `TrackLayout` (parçaların üst nesnesi).
- `Assets/_Project/Core/Karts`: yarış yolu, hız planı, sürücü (`KartDriver`) ve yol verme kuralları (`TrafficDirector`).
- `Assets/_Project/Gameplay/Karts`: `Kart` (fizik), `KartFleet` (yapay zekâ kartların tek yetkilisi, pist nesnesinin üstünde), `KartSettings`.
- `Assets/_Project/Core/Building`: `TrackSite`, elle inşaatın kuralları (kim ne taşıyor, nereye takılır, pist kilidi).
- `Assets/_Project/Gameplay/Building`: `BuildSite` (oyunda pisti değiştiren tek sınıf), açık uç işaretleri, günü açıp kapatan `KartSwitch`, `BuildSettings`. Oyuncunun tıklayıp kullandığı her şey `Gameplay/Usable.cs` sınıfından türer.
- `Assets/_Project/Core/Day`: `DayCycle`, gündüz ve akşam kuralları, sipariş listesi.
- `Assets/_Project/Gameplay/Day`: `DayManager` (gün evresini ve siparişi değiştiren tek sınıf), sipariş panosu, kamyon, oyuncunun akşam sürdüğü `RideableKart`, `DaySettings`.
- `Assets/_Project/Editor`: `TrackTycoon.Editor`. Menü "Track Tycoon": Track Builder penceresi ve gri kutu parça üretici.
- `Assets/_Project/Prefabs/Track`: parça prefab'ları; `Visual` ve `Collision` ayrı çocuklar. Mesh'ler `Art/Greybox` altında.
- `Assets/_Project/Scenes/Lot.unity`: gri kutu arsa; build ayarlarındaki tek sahne.
- `Assets/_Project/Scenes/TrackSample.unity`: altı parça tipinin hepsini kullanan örnek kapalı pist.
- `Assets/_Project/Scenes/KartTracks.unity`: beş test pisti, her birinde beş yapay zekâ kart.
- `Assets/_Project/Scenes/BuildLot.unity`: boş arsa, parça paketleri, şalter, sipariş panosu, kamyon ve oyuncunun kartı; elle inşaat ve gün döngüsü burada denenir.
- `Assets/_Project/Tests/EditMode`: `TrackTycoon.Tests.EditMode`, NUnit testleri (kurallar).
- `Assets/_Project/Tests/PlayMode`: `TrackTycoon.Tests.PlayMode`, sahnede sahte girdiyle oyuncu, inşaat ve gün testleri (ortak taban `LotTest`), gerçek fizikle kart testleri (hızlandırılmış zaman, toplam yaklaşık 8 dk).
- Ağ kütüphanesi: `docs/DECISIONS.md` D-003. Adım 6'ya kadar kurulmaz.

## Komutlar

Testler (Editor bu projeyle açıkken batch mod çalışmaz; önce kapat ya da Editor içinden Test Runner kullan).
`-testPlatform` değeri `EditMode` ya da `PlayMode`. `-nographics` ekleme. Sonuç `Logs/` altındaki XML'de:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -batchmode -projectPath C:\Projects\tracktycoonSim -runTests -testPlatform EditMode -testResults C:\Projects\tracktycoonSim\Logs\editmode-results.xml -logFile C:\Projects\tracktycoonSim\Logs\editmode.log
```

Betikten çağırırken `Start-Process -PassThru` ve `WaitForExit()` kullan; `-Wait` Unity kapandıktan sonra da
dakikalarca bekleyebiliyor. Fare bakışı testi batch modda imleç kilitlenemediği için atlanır (beklenen durum).

## Mağaza görselleri

Store ve pazarlama görselleri bu repoya girmez. Yerel kopya `docs/store-assets-originals/` (gitignore'lu),
asıl yer private `Eren-Ozcan/pictures` reposu, yerelde `C:\Projects\pictures\tracktycoonSim\`.
