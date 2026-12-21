# Ambulance Simulator

Game simulator ambulans 3D: jemput pasien, antar ke rumah sakit sebelum waktu habis.

## Fitur

- 1000 tantangan prosedural, dari Mudah sampai Legendaris, dengan bintang dan progres tersimpan
- Pasien stabil/kritis dengan bar kondisi, tiga rumah sakit
- Kota 3D detail: gedung, rumah, pohon, pejalan kaki, polisi lalu lintas, lampu lalu lintas, lalu lintas kendaraan
- Langit detail berawan berlapis, tekstur mobil jelas, sungai realistis beriak dengan refleksi dan buih tepi
- Peta kota diperluas dan karakter orang lebih detail
- Tabrakan solid untuk pohon, trotoar, mobil, hewan, manusia, gedung, tiang, dan pagar
- Controller sentuh: panah kiri/kanan, pedal GAS/REM, sirene, nitro
- Minimap, cuaca siang/sore/malam, garasi upgrade, pencapaian
- Visual mobile diperbaiki: mode Sangat Hemat tetap tajam (FXAA + sharpening, pixel ratio 0,92), grafik dipertajam dengan anisotropic filtering, kualitas render adaptif anti-ngeframe untuk HP (mode Hemat)

## Struktur

- `web/ambulance-simulator.html` — game web 3D satu file, buka langsung di browser
- `android-app/` — proyek Android WebView (Kotlin) pembungkus versi web, landscape, offline
- `unity-project/` — proyek Unity C# prosedural (Editor 6000.3.31f1 LTS)

## Cara main (web)

Buka `web/ambulance-simulator.html` di browser, tekan **Mulai Bertugas**.
Kontrol keyboard: WASD/panah untuk berkendara, Space rem, L sirene, C kamera, R reset posisi.
Di HP gunakan tombol sentuh di layar.

## Build Android

Butuh Android SDK dan JDK 17. Salin game web terbaru ke
`android-app/app/src/main/assets/index.html`, lalu:

```bash
cd android-app
./gradlew assembleDebug
```

Catatan: ikon launcher PNG tidak ikut terpush (push teks saja), tambahkan ikon
sendiri di `android-app/app/src/main/res/mipmap-*/` sebelum build.

## Build Unity

Buka `unity-project/` di Unity Hub (Editor 6000.3.31f1), aktifkan lisensi
Personal, lalu jalankan `BuildGame.BuildAndroid` dari menu editor atau batchmode.
