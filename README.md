# AnadoluRailSimURP (Unity URP, C#)

Bu proje, mobil 60 FPS hedefli ve **6 ayrı modülden** oluşan modüler bir Unity **URP (Universal Render Pipeline)** 3D tren simülasyonu iskeletidir.

## Modüller ve Dosya Yapısı

1. **`TrackSplineAndLOD`** (`Assets/Scripts/TrackSplineAndLOD/`)
   - `TrackSplineEvaluator.cs`: Eğimli, S-virajlı ve yatay elevasyonlu (cant/superelevation) Catmull-Rom ray hattı; tünel/viyadük/makas bölgeleri ve hız sınırı verisi.
   - `RailSwitchNode.cs`: Ana hat ile yan hat arasında yumuşak S-eğrili makas geçişi ve animasyonlu makas dili.
   - `TrackLODBuilder.cs`: Sürekli Vignoles ray ve balast şeridi ile `LODGroup` gruplu (`LOD0` travers + ray klipsi, `LOD1` sadeleştirilmiş travers) ve `Static` (Occlusion Culling uyumlu) ray parçaları.

2. **`TrainPhysicsAndBraking`** (`Assets/Scripts/TrainPhysicsAndBraking/`)
   - `TrainPhysicsController.cs`: Gaz (çekiş eğrisi), dinamik (elektrikli) + pnömatik havalı fren (basınç gecikmeli), eğim ağırlığı, yağmur şiddetine bağlı **ıslak ray tutunma kaybı (patinaj)** ve uzayan tahmini fren mesafesi.
   - `BogieSuspensionRig.cs`: Ön/arka bogie ve dönen tekerlek takımları; yay-sönümleyici süspansiyon (düşey sekme, viraj yatması, gaz/fren eğilmesi, ek yeri darbesi).

3. **`SignalingAndATC`** (`Assets/Scripts/SignalingAndATC/`)
   - `SignalBlock.cs`: Kırmızı / Sarı / Yeşil blok sinyalleri ve URP `MaterialPropertyBlock` emisyon kontrolü.
   - `SpeedLimitSign.cs`: Hat kenarı hız sınırı levhaları.
   - `ATCSystemController.cs`: Kırmızı sinyal ihlali (SPAD) veya hız aşımında kabin içi uyarı üretir ve süre dolarsa otomatik acil fren tetikler.

4. **`WetSurfaceAndLighting`** (`Assets/Scripts/WetSurfaceAndLighting/` + `Assets/Shaders/`)
   - `WetPBRSurface.shader`: Yağmur şiddetine (`_GlobalRainIntensity`) bağlı dinamik roughness/smoothness, su birikintisi koyulaşması, prosedürel yağmur halkası normal dalgalanması ve planar yansıma karışımı.
   - `VolumetricHeadlightCone.shader`: Sis içine giren yumuşak Fresnel kenarlı, eklemeli (additive) far ışık huzmesi konisi.
   - `PlanarReflectionProbe.cs`: Ray ve peron yüzeyleri için düşük çözünürlüklü mobil planar yansıma kamerası.
   - `WetSurfaceAndLightingController.cs`: Yağmur ıslaklığını, far gücünü ve tünel giriş/çıkış aydınlatma & sis geçişini otomatik yönetir.

5. **`ParticlesAndAudio`** (`Assets/Scripts/ParticlesAndAudio/`)
   - `TrainParticlesController.cs`: Sert fren/patinaj kıvılcımı, ıslak ray spreyi ve tünelde otomatik kapanan yağmur emisyonu.
   - `TrainAudioAndShake.cs`: Harici ses dosyası gerektirmeyen prosedürel fallback kliplerle ek yeri *"ta-dam"* sesi, rüzgâr/yağmur katmanı, fren ıslığı, çift tonlu korna ve kabin/kamera titreşimi.

6. **`MobileHUDAndPerf`** (`Assets/Scripts/MobileHUDAndPerf/` + `Assets/Editor/`)
   - `TrainCameraController.cs`: `KABİN` / `BOGİ` / `DIŞ TAKİP` kamera geçişi, hıza bağlı dinamik FOV ve sarsıntı entegrasyonu.
   - `MobileHUDController.cs`: Dokunmatik gaz/fren kolu, yağmur kaydırıcısı, kamera/far/korna/acil fren butonları, ATC uyarı bandı ve `60 FPS` hedef ayarı.
   - `MobileASTCTextureProcessor.cs`: Android ve iOS doku içe aktarımında otomatik **ASTC 4x4** (normal/UI) ve **ASTC 6x6** (PBR) sıkıştırması.
   - `TrainSimSceneBuilder.cs`: Tek tıkla tüm 6 modülü bağlayan sahne kurucu ve Occlusion Culling ayarlayıcı.

## Unity'de Açma ve Android APK Alma

1. **Unity Hub** üzerinden `2022.3 LTS` (veya `Unity 6`) ile `AnadoluRailSimURP` klasörünü açın.
2. Üst menüden **`Anadolu Rail Sim > Build Demo Scene & Configure Mobile Perf`** seçeneğini çalıştırın.
3. İsterseniz `Window > Rendering > Occlusion Culling` sekmesinden **Bake** işlemini tamamlayın.
4. `File > Build Settings > Android` seçip **Texture Compression: ASTC** olarak **Build** alın.
