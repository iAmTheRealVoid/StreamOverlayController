# Stream Overlay Controller

Windowsos asztali overlay vezérlő és magyar (Edge Neural) TTS felolvasó TikTok Live adásokhoz, saját helyi WebSocket böngészőforrással és vizuális elrendezés-szerkesztővel.

Verzió: **v1.0.6** · Windows 10/11 (64-bit) · .NET 10 WPF · MIT licenc · [Letöltés (Releases)](https://github.com/iAmTheRealVoid/StreamOverlayController/releases/latest)

## Mit tud?

- **Vászon szerkesztő (9:16 és 16:9):** drag-and-drop elrendezés, méretezés, forgatás, rétegsorrend és élő előnézet TikTok Live Studio és OBS alá.
- **Ranglisták és alertek:** Top Ajándékozók, Top Kedvelők, egyedi képkeret, valamint testreszabható ajándék, követés és kedvelés mérföldkő értesítések (saját vagy MyInstants hangokkal).
- **Neural TTS felolvasó:** külön TTS menüpont, élő üzenetlista 1 kattintásos némítással, szerkeszthető tiltólista (cooldown, duplikáció, flood- és nem-latin spam szűrés, auto-mute) és kereshető kiejtési szótár.
- **TikTok LIVE Studio ellenőrzés-figyelő:** figyeli a Studio `LS-renderer*.log` fájlját, és ha bejön az inaktivitási ellenőrzés, fókuszlopás nélkül (fullscreen játékok felett is) feldob egy 5 perces visszaszámláló riasztást választható hangkimenettel és 7 mp-es teszt visszaszámlálással.
- **Játékvezérlés (GameControl):** nézői eseményekre (követés, gift, kedvelés mérföldkő) köthető billentyűzet- és egérműveletek, futó ablakokból választható célablak szűrővel, drag-and-drop műveletsor-rendezéssel, `F9` azonnali leállítással és alapból átlátszó `/game-guide.html` útmutató overlay-jel.
- **Hibakeresési mód (Debug Mode):** opcionális kapcsoló a Beállításokban a `Nyers / Debug` naplófül és a fontosabb háttérhibák felületi megjelenítéséhez, plusz egykattintásos `Log mappa megnyitása` gomb.
- **Három nyelv:** magyar, angol és német (`hu` / `en` / `de`) felület.
- **Beépített frissítés-ellenőrzés:** szól, ha van új verzió a GitHub Releases oldalon.

*(A TikTok fiók WebView2 bejelentkezés jelenleg tesztelés alatt áll, ezért a felületen még szürkítve szerepel.)*

## Telepítés

Nincs szükség külön .NET vagy Node.js telepítésére, a telepítő mindent tartalmaz.

1. Töltsd le a legfrissebb `StreamOverlayController-Setup-v*.exe` fájlt a [Releases](https://github.com/iAmTheRealVoid/StreamOverlayController/releases/latest) oldalról.
2. Futtasd a telepítőt. Mivel nincs fizetős kódaláíró tanúsítvány, a Windows SmartScreen rákérdezhet az első indításkor (*További információk → Futtatás mindenképp*).
3. Eltávolításkor a telepítő külön megkérdezi (alapból Nem), hogy törölje-e a mentett beállításokat és asseteket is (`%AppData%\StreamOverlayController`).

## EulerStream API kulcs beállítása

A TikTok Live csatlakozáshoz egy ingyenes [EulerStream](https://www.eulerstream.com/) API kulcs kell:

1. Regisztrálj az EulerStream oldalán, és hozz létre egy API kulcsot a **Dashboard / API Keys** menüben.
2. Az alkalmazásban nyisd meg a **Beállítások** fület, add meg a TikTok csatornaneved és az API kulcsot, majd kattints a **Mentés** gombra.

## Bekötés TikTok Live Studio / OBS alá

Adj hozzá egy új **Browser Source** forrást ezzel az URL-lel:

```text
http://127.0.0.1.nip.io:8787/
```

Ajánlott felbontás: `1080 × 1920` (álló 9:16) vagy `1920 × 1080` (fekvő 16:9).

Ha külön-külön szeretnéd elhelyezni az elemeket, ezekkel az útvonalakkal külön is behúzhatók:

- `http://127.0.0.1.nip.io:8787/core/overlay-host.html?module=coins` (Top Ajándékozók)
- `http://127.0.0.1.nip.io:8787/core/overlay-host.html?module=likes` (Top Kedvelők)
- `http://127.0.0.1.nip.io:8787/core/overlay-host.html?module=alert` (Értesítések)
- `http://127.0.0.1.nip.io:8787/core/overlay-host.html?module=frame` (Egyedi képkeret)
- `http://127.0.0.1.nip.io:8787/game-guide.html?theme=transparent` (Játékvezérlés útmutató; témák: `glass`, `dark`, `neon`, `transparent`, opcionális `&keys=1`, `&title=...`)

## Játékvezérlés és anti-cheat figyelmeztetés

> [!WARNING]
> **Ne használd a Játékvezérlés funkciót online multiplayer, kernel anti-cheattel védett játékokban** (pl. Rainbow Six Siege, Warzone, Valorant, Fortnite, CS2, Apex Legends, Tarkov, PUBG). A külső `SendInput` bemenetek és az alacsony szintű input-hookok makrózásnak látszhatnak, ami tiltással járhat. Ez a rész csak single-player, offline, böngészős vagy party játékokhoz való.

A Játékvezérlés minden indításkor **alapból kikapcsolva** indul, és kikapcsolt állapotban egyetlen Win32 billentyűzet- vagy egér-hook sem fut. Ha mégis bekapcsolva maradna, amikor egy ismert anti-cheates játék kerül fókuszba, a program blokkolja az inputot és automatikusan kikapcsolja a modult.

## Biztonság

- A beépített HTTP/WebSocket szerver kizárólag lokálisan (`127.0.0.1` / `localhost`) hallgat, ellenőrzi a `Host` és `Origin` fejléceket, `Content-Security-Policy` fejlécet ad vissza, védi az útvonalakat path traversal ellen, és az `%AppData%` könyvtárból csak médiafájlokat (SVG nélkül) szolgál ki.
- Az EulerStream API kulcs és a session adatok Windows DPAPI-val (`CurrentUser`) titkosítva vannak tárolva, és a debug logok automatikusan maszkolják (`[REDACTED]`) az API kulcsot.
- A külső CDN script (`lottie-web`) SHA-512 Subresource Integrity ellenőrzéssel töltődik, a MyInstants letöltések pedig csak HTTPS-en, fix hostról, méret- és MP3-fejléc ellenőrzéssel mennek.
- A saját kép- és hangfeltöltéseknél kiterjesztés-ellenőrzés és `25 MB` fájlméret-limit védi az appot és a helyi szervert.
- A beépített frissítés-ellenőrző nem futtat automatikusan letöltött exe-t, csak megnyitja a GitHub Releases oldalt.

## Fordítás forráskódból

Követelmények: Windows 10/11, .NET 10 SDK, Node.js 20+.

```bash
git clone https://github.com/iAmTheRealVoid/StreamOverlayController.git
cd StreamOverlayController/StreamOverlayController
npm install
dotnet build -c Release
dotnet run -c Release
```

Részletesebb mappaleírás és belső felépítés: [StreamOverlayController/PROJECT_MAP.md](StreamOverlayController/PROJECT_MAP.md).

## Hozzájárulás és támogatás

Ingyenes, nyílt forráskódú hobbi projekt. Hibajelentés és ötlet jöhet az [Issues](https://github.com/iAmTheRealVoid/StreamOverlayController/issues) fülre, Pull Requesteket is szívesen látok.

Ha hasznos volt és meghívnál egy kávéra: [Ko-fi](https://ko-fi.com/iamtherealvoid)
