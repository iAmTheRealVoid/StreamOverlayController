<div align="center">

# Stream Overlay Controller

**Moduláris TikTok Live overlay vezérlő és Neural TTS felolvasó Windowsra, saját vizuális vászon szerkesztővel és helyi WebSocket böngészőforrással.**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Release](https://img.shields.io/badge/Verzió-v1.0.6-22C55E?style=for-the-badge)
![License](https://img.shields.io/badge/Licenc-MIT-F59E0B?style=for-the-badge)

</div>

---

## Főbb funkciók

| Modul / Funkció | Leírás |
| :--- | :--- |
| **Vászon szerkesztő** | Álló (`9:16`) és fekvő (`16:9`) profilok, drag-and-drop elrendezés, méretezés, forgatás, rétegsorrend és OBS-szerű forrás-elrejtés. |
| **Élő ranglisták & alertek** | Top Ajándékozók, Top Kedvelők, egyedi képkeret, valamint ajándék, követés és kedvelés mérföldkő értesítések (saját vagy MyInstants hanggal). |
| **Neural TTS felolvasó** | Külön TTS menüpont, élő üzenetlista 1 kattintásos némítással, szerkeszthető anti-spam tiltólista és 200+ szavas kiejtési szótár. |
| **TikTok Studio ellenőrzés-figyelő** | `LS-renderer*.log` figyelés, fókuszlopás nélküli 5 perces riasztás fullscreen játékok felett is, választható hangkimenettel és 7 mp-es teszttel. |
| **Játékvezérlés & Útmutató overlay** | Nézői eseményekre köthető billentyűzet-/egérakciók, futó-ablak szűrő, drag-and-drop műveletsor, `F9` azonnali leállítás és `/game-guide.html`. |
| **Hibakeresési mód & többnyelvűség** | Debug mód és Log mappa gomb a Beállításokban, háromnyelvű (`hu` / `en` / `de`) felület és beépített GitHub frissítés-ellenőrző. |

*(A TikTok fiók WebView2 bejelentkezés jelenleg tesztelés alatt áll, ezért a felületen még szürkítve szerepel.)*

---

## Telepítés

Nincs szükség külön .NET vagy Node.js telepítésére, a telepítő mindent tartalmaz.

* **Letöltés:** **[Releases (Kiadások)](https://github.com/iAmTheRealVoid/StreamOverlayController/releases/latest)**

1. Töltsd le és indítsd el a legfrissebb `StreamOverlayController-Setup-v*.exe` fájlt.
2. Kövesd a telepítővarázsló lépéseit (választható asztali ikonnal).
3. Indítsd el a **Stream Overlay Controller** alkalmazást a Start menüből vagy a telepítés végén.

> [!NOTE]
> Mivel nincs fizetős kódaláíró tanúsítvány, a Windows SmartScreen rákérdezhet első indításkor (*További információk → Futtatás mindenképp*). Eltávolításkor a telepítő külön megkérdezi (alapból Nem), hogy törölje-e a mentett beállításokat és asseteket (`%AppData%\StreamOverlayController`).

---

## EulerStream API kulcs

A TikTok Live csatlakozáshoz egy ingyenes [EulerStream](https://www.eulerstream.com/) API kulcs szükséges:

1. Regisztrálj az EulerStream oldalán, és hozz létre egy API kulcsot a **Dashboard / API Keys** menüben.
2. Az alkalmazásban nyisd meg a **Beállítások** fület, írd be a TikTok csatornaneved és az API kulcsot, majd kattints a **Mentés** gombra.

---

## Bekötés TikTok Live Studio / OBS alá

Adj hozzá egy új **Browser Source** forrást ezzel az URL-lel:

```text
http://127.0.0.1.nip.io:8787/
```

Ajánlott felbontás: `1080 × 1920` (álló `9:16`) vagy `1920 × 1080` (fekvő `16:9`).

Ha külön-külön szeretnéd elhelyezni a modulokat:

| Útvonal | Megjelenített modul |
| :--- | :--- |
| `/core/overlay-host.html?module=coins` | Csak a Top Ajándékozók ranglista |
| `/core/overlay-host.html?module=likes` | Csak a Top Kedvelők ranglista |
| `/core/overlay-host.html?module=alert` | Csak az animált értesítések (Alert Box) |
| `/core/overlay-host.html?module=frame` | Csak az egyedi képkeret |
| `/game-guide.html?theme=transparent` | Játékvezérlés útmutató (`glass`, `dark`, `neon`, `transparent`; opcionális `&keys=1`, `&title=...`) |

---

## Játékvezérlés és Anti-Cheat figyelmeztetés

> [!WARNING]
> **Ne használd a Játékvezérlés funkciót online multiplayer, kernel anti-cheattel védett játékokban** (pl. Rainbow Six Siege, Warzone, Valorant, Fortnite, CS2, Apex Legends, Tarkov, PUBG). A külső `SendInput` bemenetek és az alacsony szintű input-hookok makrózásnak látszhatnak, ami tiltással járhat. Ez a modul csak single-player, offline, böngészős vagy party játékokhoz való.

* **Alapértelmezés szerint kikapcsolva indul** (`Enabled = false`): ilyenkor egyetlen Win32 billentyűzet- vagy egér-hook sem fut.
* **Automatikus anti-cheat védelem:** ha bekapcsolva maradna, és egy ismert védett játék kerül fókuszba, a program blokkolja az inputot és leállítja a modult.

---

## Biztonság

* A helyi HTTP/WebSocket szerver csak loopbacken (`127.0.0.1` / `localhost`) hallgat, `Host`/`Origin` ellenőrzéssel, `Content-Security-Policy` fejléccel és path traversal védelemmel.
* Az EulerStream API kulcs és a session adatok Windows DPAPI-val (`CurrentUser`) titkosítva vannak tárolva, a debug logok pedig maszkolják (`[REDACTED]`) a kulcsot.
* A külső `lottie-web` CDN script SHA-512 Subresource Integrity ellenőrzéssel töltődik, a MyInstants letöltések pedig HTTPS-en, fix hostról, méret- és MP3-fejléc ellenőrzéssel mennek.
* A saját kép- és hangfeltöltéseknél kiterjesztés-ellenőrzés és `25 MB` méretlimit van (SVG kizárva az `%AppData%` kiszolgálásból).
* A beépített frissítés-ellenőrző nem futtat automatikusan letöltött exe-t, csak megnyitja a GitHub Releases oldalt.

---

## Fejlesztőknek

**Követelmények:** Windows 10/11, .NET 10 SDK, Node.js 20+

```bash
git clone https://github.com/iAmTheRealVoid/StreamOverlayController.git
cd StreamOverlayController/StreamOverlayController
npm install
dotnet build -c Release
dotnet run -c Release
```

Részletes architektúra és fájlszintű leírás: [StreamOverlayController/PROJECT_MAP.md](StreamOverlayController/PROJECT_MAP.md).

<details>
<summary>Projektstruktúra</summary>

```text
StreamOverlayController/
├── installer.iss           # Inno Setup telepítőszkript
├── README.md
└── StreamOverlayController/
    ├── PROJECT_MAP.md      # Részletes architektúra- és fájlszintű térkép
    ├── AppLocalization.cs  # Háromnyelvű (hu/en/de) szótár és sablonok
    ├── AssetCatalog.cs     # Ajándék- és asset-feloldó
    ├── MyInstantsService.cs# Hangeffekt kereső és letöltő
    ├── SecretStore.cs      # DPAPI titkosított kulcs-/session-tároló
    ├── tiktok-bridge.js    # Node.js TikTok Live híd
    ├── Audio/              # Helyi hanglejátszás (LocalSoundPlayer)
    ├── Engine/             # LiveEngine, LiveEngine.Events, LiveEngine.Server
    ├── GameControl/        # GameControlModels, GameActionService, GameInputController
    ├── TikTok/             # TikTokBridgeClient, TikTokStudioWatcher
    ├── Tts/                # EdgeNeuralTtsProvider, TtsService, TtsTextProcessor, TtsSpamFilter, szótár, tiltólista
    ├── UI/                 # MainWindow.*, OverlaysView.*, TtsView.*, GameControlView.*, dialógusok, UiHelpers
    ├── Overlay/            # core/overlay-host.*, modules/{alert,coins,frame,likes}, game-guide.*
    ├── Styles/             # OverlayTheme.xaml
    └── Assets/             # gifts.json, gift-box.json, ikonok és hangok
```

</details>

---

## Hozzájárulás és támogatás

Ingyenes, nyílt forráskódú hobbi projekt. Hibajelentés és ötlet jöhet az [Issues](https://github.com/iAmTheRealVoid/StreamOverlayController/issues) fülre, Pull Requesteket is szívesen látok.

Ha hasznos volt és meghívnál egy kávéra:

[![Ko-fi](https://img.shields.io/badge/Ko--fi-Támogatás-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white)](https://ko-fi.com/iamtherealvoid)
