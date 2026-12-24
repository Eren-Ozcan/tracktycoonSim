# Track Tycoon Simulator: geliştirme pipeline'ı

Çalışma adı geçicidir, değişebilir. Kodda oyun adını tek bir sabitte tut.

## Akış

```
0 Kurulum
   ↓
1 Pist parçaları ──→ 2 Yapay zekâ kart ──→ KARAR 1: kart her pistte tur atıyor mu?
                                              │ hayır → 1-2'ye dön
                                              ↓ evet
3 Elle inşaat ──→ 4 Gün döngüsü ──→ 5 Müşteri ve para
                                              ↓
                                    KARAR 2: oynaması eğlenceli mi?
                                              │ hayır → 3-5'i değiştir, ilerleme
                                              ↓ evet
6 Co-op testi ──→ 7 Tamir, yakıt, kaza ──→ 8 Kayıt ve arayüz ──→ 9 Asset ──→ İLK SÜRÜM
                                                                               ↓
                              Sonrası: personel → drift → lastik dükkânı → büyük pist
```

## Her adımda çalışma biçimi

1. Claude Code'a yalnızca o adımın görevini ver.
2. Önce plan iste, planı oku, sonra kod yazdır.
3. Kod derlensin, otomatik testler geçsin.
4. Unity'de kendin oyna ve "Bitti sayılır" listesini kontrol et.
5. Commit at. Sonraki adıma yeni bir oturumla başla.

Bir adım bitmeden sonrakine geçme. Hata çıkarsa Console'daki tam hata metnini yapıştır.

## Değişmez kurallar

Bunları projenin `CLAUDE.md` dosyasına da koy.

- Motor Unity, dil C#. Görsel stil low-poly. Low-poly set oyuna girdi, gri kutu sahneler de duruyor (kullanıcı kararı, 2026-12-24; D-009).
- Bakış birinci şahıs. Oyuncu işleri menüden değil, eliyle yapar.
- Pist yolu gündüz değişmez. Yalnızca akşam, kapanıştan sonra değişir.
- Parçaları oyuncu taşır, döndürür ve takar. Kendiliğinden yerleşmezler.
- Akşamın süresi yoktur. Günü oyuncu bitirir.
- Pist kapalı bir tur oluşturmuyorsa gün başlatılamaz.
- Para, gün, pist ve müşteri durumunu tek yetkili sistem değiştirir. Oyuncu kodu yalnızca istek gönderir. Co-op bunun üstüne kurulacak.
- Oyun kuralları (para, pist bağlantısı, memnuniyet) sahneden bağımsız C# sınıflarındadır ve testleri vardır.
- Fiyat ve denge sayıları koda gömülmez, ScriptableObject'te durur.
- İstenmeyen özellik eklenmez. Kapsam dışı bir fikir varsa not olarak yazılır.

## Adım 0: Kurulum

**Görev:**
> PIPELINE.md dosyasını oku. Unity projesi için klasör yapısını, assembly definition'ları, EditMode test düzenini ve Unity'ye uygun .gitignore dosyasını hazırla. Birinci şahıs yürüme ve bakma ekle. Co-op için ağ kütüphanesi seçeneklerini güncel belgelerine bakarak karşılaştır, birini öner, henüz kurma.

**Bitti sayılır:**
- [ ] Proje hatasız açılıyor, boş sahnede yürünebiliyor
- [ ] Örnek bir test çalışıyor
- [x] Ağ kütüphanesine karar verildi

## Adım 1: Pist parçaları

**Görev:**
> Izgaraya oturan modüler pist sistemi yaz. Parçalar: düzlük, uzun düzlük, sola ve sağa viraj, geniş viraj, start çizgisi. Her parçanın giriş ve çıkış noktası ile orta çizgisi olsun. Bağlantıları denetleyen, pistin tek bir kapalı tur oluşturup oluşturmadığını söyleyen sahneden bağımsız bir sınıf yaz ve test et. Şimdilik pistler editörden kurulabilsin.

**Bitti sayılır:**
- [ ] Parçalar boşluksuz birleşiyor
- [ ] Kapalı tur, açık uç ve üst üste binen parça doğru algılanıyor
- [ ] Bu üç durumun testi var

## Adım 2: Yapay zekâ kart

En riskli adım budur.

**Görev:**
> Kapalı pistin orta çizgilerinden tek bir yarış yolu üret. Bu yolu izleyen, viraja göre yavaşlayan bir kart sürücüsü yaz. Yol yalnızca gün başlarken hesaplansın. Kart yoldan çıkarsa veya takılırsa bunu algılasın ve yola dönsün. Sonra aynı pistte 5 kart birbirine yol verecek şekilde sürsün. Farklı düzende 5 test pisti hazırla.

**Bitti sayılır:**
- [ ] Tek kart, 5 test pistinin hepsinde 10 tur atıyor
- [ ] 5 kart aynı anda kalıcı olarak kilitlenmeden sürüyor
- [ ] Sen rastgele yeni bir pist kurunca da çalışıyor

**KARAR 1:** Bunlar olmadan ilerleme. Olmuyorsa önce parça çeşidini azalt, virajları genişlet.

## Adım 3: Elle inşaat

**Görev:**
> Oyuncu yerdeki parçayı eline alsın, taşısın, döndürsün, ızgaraya taksın ve söksün. Takmadan önce nereye oturacağı görünsün; uygun değilse kırmızı olsun. Eksik bağlantılar pistte işaretlensin.

**Bitti sayılır:**
- [ ] Boş arsada editöre dokunmadan tam bir pist kurulabiliyor
- [ ] Takılan parça sökülüp başka yere konabiliyor
- [ ] Kurulan pistte yapay zekâ kart tur atıyor

## Adım 4: Gün döngüsü

**Görev:**
> İki evreli gün sistemi yaz: gündüz ve akşam. Gündüz pist parçaları kilitli. Pist geçerliyse oyuncu günü açabilsin. Gün sonunda son seans bitsin, sonra akşam başlasın. Sipariş edilen parçalar akşam kamyonla gelsin. Günü oyuncu bitirsin. Akşam oyuncu bir karta binip kendi pistini sürebilsin.

**Bitti sayılır:**
- [ ] Gündüz pist değiştirilemiyor
- [ ] Geçersiz pistle gün açılamıyor
- [ ] Arka arkaya 3 gün sorunsuz oynanıyor

## Adım 5: Müşteri ve para

**Görev:**
> İki müşteri tipi ekle: aile ve hız meraklısı. Müşteri gelsin, sıraya girsin, oyuncu bilet kessin ve kart versin, müşteri sürsün, memnuniyetine göre ayrılsın. Memnuniyeti pistin zorluğu, hızı ve bekleme süresi belirlesin. Gün sonu özeti gelir, gider ve şikâyetleri göstersin. Başlangıç değerleri: bilet 20, yakıt 4, pist parçası 150, yeni kart 1.000.

**Bitti sayılır:**
- [ ] Kolay pist aileyi, zor pist hız meraklısını memnun ediyor
- [ ] Gün sonu hesabı doğru, testi var
- [ ] Oyuncu parça alıp pistini büyütebiliyor

**KARAR 2:** Oyunu 3-5 kişiye oynat, konuşmadan izle. İkinci pistini kendiliğinden kurmak isteyen çıkmıyorsa özellik ekleme, bu döngüyü değiştir.

## Adım 6: Co-op testi

**Görev:**
> Adım 0'da seçilen ağ kütüphanesini ekle. İki oyuncu aynı arsada parça taşıyıp pist kurabilsin, biri bilet keserken diğeri başka iş yapabilsin. Para ve pist durumunu odayı kuran yönetsin. Tek kişilik oyun, tek oyunculu oda olarak aynı koddan çalışsın.

**Bitti sayılır:**
- [ ] İki bilgisayarda aynı pist görünüyor
- [ ] Aynı parçayı iki kişi birden alamıyor
- [ ] Tek kişilik oyun bozulmadı

## Adım 7: Tamir, yakıt, kaza

**Görev:**
> Kartlar yakıt harcasın ve hasar alsın. Kaza ihtimalini viraj sertliği ve hız artırsın, bariyer hasarı azaltsın. Oyuncu garajda elle yakıt doldursun ve tamir etsin. Pistte kalan kartı oyuncu çeksin.

**Bitti sayılır:**
- [ ] Sert virajlı pist gözle görülür biçimde daha çok tamir çıkarıyor
- [ ] İki oyuncuyla da çalışıyor

## Adım 8: Kayıt ve arayüz

**Görev:**
> Pist, para, gün ve kartları kaydedip yükle. Kayıt dosyasında sürüm numarası olsun. Ana menü, duraklatma, ayarlar ve sipariş ekranını yap. Metinler Türkçe ve İngilizce için ayrı dosyada dursun.

**Bitti sayılır:**
- [ ] Oyun kapatılıp açılınca aynı yerden devam ediyor
- [ ] Oyunu ilk kez gören biri yardımsız pist kurabiliyor

## Adım 9: Asset

Satın almayı ve görsel seçimi sen yaparsın.

İlk low-poly set 2026-12-24'te erken alındı (D-009). Bu adım kalan modelleri ve son görsel seçimi kapsar.

- Araç, bina, müşteri ve animasyon: hazır low-poly paket, mümkünse tek yapımcıdan
- Pist parçası ve bariyer: kendi modelin, adım 1'deki ızgara ölçüsüyle

**Görev:**
> Gri kutu prefab'larını yeni modellerle değiştir. Çarpışma kutularına, bağlantı noktalarına ve oyun koduna dokunma.

**Bitti sayılır:**
- [ ] Adım 2'deki test pistleri yeni modellerle de çalışıyor
- [ ] Hedef bilgisayarda akıcı

## İlk sürümden sonra

Her biri aynı düzenle, ayrı bir adım olarak eklenir: personel, etkinlikler ve itibar, drift alanı, lastik dükkânı, büyük pist.
