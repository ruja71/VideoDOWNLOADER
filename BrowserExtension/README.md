# Browser Extension - Video Downloader

## Instalacija u Chrome/Edge

1. Otvori Chrome/Edge i idi na `chrome://extensions` (ili `edge://extensions`)
2. Uključi **Developer mode** (prekidač u gornjem desnom uglu)
3. Klikni **Load unpacked** i izaberi ovaj folder (`BrowserExtension`)
4. Ekstenzija "Video Downloader" će se pojaviti na listi

## Kako radi

- Kada posetiš stranicu sa video sadržajem, ekstenzija automatski dodaje **Download Video** i **Download Audio** dugmad
- Podržani sajtovi: YouTube, bilo koji sajt sa `<video>` elementom, direktni linkovi ka video fajlovima
- Klikom na dugme šalje URL desktop aplikaciji preko `http://localhost:9876/download?url=...`
- Desktop aplikacija (VideoDownloader.UI.exe) mora biti pokrenuta da bi prihvatala zahteve

## Struktura fajlova

- `manifest.json` - konfiguracija ekstenzije (Manifest V3)
- `content.js` - skripta koja detektuje video URL-ove i dodaje dugmad na stranicu
- `background.js` - service worker koji prosleđuje zahteve ka lokalnom serveru
- `popup.html` - prozorčić koji se otvara klikom na ikonicu ekstenzije
- `icons/` - ikonice (16, 48, 128 px)

## Testiranje

1. Pokreni `VideoDownloader.UI.exe`
2. U Chrome/Edge-u otvori neki video sajt (npr. YouTube)
3. Ekstenzija će dodati dugmad iznad video playera
4. Klikni **Download Video** ili **Download Audio**
5. Status će pokazati "✓ Sent!" ako je aplikacija pokrenuta

## Port

Server sluša na **port 9876** po default-u. Ako promeniš port u aplikaciji, ažuriraj i `LOCAL_SERVER` u `content.js` i `background.js`.
