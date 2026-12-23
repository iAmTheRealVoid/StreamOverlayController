<div align="center">

# Stream Overlay Controller

**Modern, moduláris TikTok Live overlay vezérlő és Neural TTS (szövegfelolvasó) asztali alkalmazás Windowsra — beépített stúdió-vászon szerkesztővel és valós idejű WebSocket böngészőforrással.**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Release](https://img.shields.io/badge/Verzió-v1.0.4-22C55E?style=for-the-badge)
![License](https://img.shields.io/badge/Licenc-MIT-F59E0B?style=for-the-badge)

</div>

---

## Főbb funkciók

| Modul / Funkció | Leírás |
| :--- | :--- |
| **Stúdió Vászon Szerkesztő** | Álló (`9:16`) és fekvő (`16:9`) profilok kezelése, fogd-és-vidd pozicionálás, átméretezés, forgatás, rétegkezelés és mágneses igazítás. |
| **Élő Ranglisták** | Valós idejű **Top Ajándékozók** (érme számláló) és **Top Kedvelők** (lájk számláló) dobogós kiemeléssel, testreszabható kártyatémákkal és automatikus szobaváltásos nullázással. |
| **Animált Értesítések (Alerts)** | Testreszabható, három nyelven szinkronizált sablonok (tooltippel és régi `Like` mérföldkő sablon-fallbackkel), letisztult hangnév-megjelenítés (`MyInstants` integrációval) és ikonok ajándékozáshoz, új követőkhöz és lájk mérföldkövekhez. |
| **TikTok Fiók** | Beépített WebView2 bejelentkező modul és titkosított tárolás (`SecretStore`) *(tesztelés alatt — átmenetileg nem aktív, a felületen inaktív/szürkített állapotban jelenik meg)*. |
| **Neural TTS (Szövegfelolvasó)** | Különválasztott `TtsService` + `TtsTextProcessor` architektúra élő frissülő `tts-dictionary.json` szótárral: okos név- és szövegszűrés, `@válasz` felismerés magyar `-nak/-nek` ragozással, változatos felvezetők és újracsatlakozási burst védelem. |
| **Moduláris WebSocket Overlay** | Alacsony késleltetésű helyi szerver és központi host (`/core/overlay-host.html`), amely dinamikusan tölti be a `coins`, `likes`, `alert` és `frame` modulokat **TikTok Live Studio** vagy **OBS Studio** alá. |
| **Automatikus frissítés** | Beépített verzióellenőrzés (`UpdateCheckerDialog` — indításkor és kézileg a Beállításokban) egykattintásos letöltéssel és telepítéssel. |
| **Többnyelvű felület** | Teljes magyar, angol és német nyelvi támogatás — automatikus, reset nélküli előnézet- és sablon-szinkronnal a felület és a böngészős overlay között. |

---

## Letöltés és telepítés (Felhasználóknak)

Nincs szükség külön .NET vagy Node.js telepítésére — a telepítő minden szükséges összetevőt tartalmaz:

* **Közvetlen letöltés:** **[`Releases (Kiadások)`](https://github.com/iAmTheRealVoid/StreamOverlayController/releases/latest)**

**Telepítés menete:**
1. Töltsd le és indítsd el a legfrissebb telepítőt (`StreamOverlayController-Setup-v*.exe`).
2. Kövesd a telepítővarázsló lépéseit (választható asztali ikonnal).
3. Indítsd el a **Stream Overlay Controller** alkalmazást a Start menüből vagy a telepítés végén.

> [!NOTE]
> Mivel az alkalmazás nem rendelkezik fizetős digitális aláírással, első indításkor a Windows SmartScreen figyelmeztetést jeleníthet meg. Kattints a **További információk (More info)**, majd a **Futtatás mindenképp (Run anyway)** gombra.

Eltávolításkor a programfájlok törlése után a telepítő rákérdez (alapból Nem), hogy törölje-e a mentett beállításokat, az elrendezést, a saját asseteket és a TikTok bejelentkezési adatokat is (`%AppData%\StreamOverlayController`).

---

## EulerStream API kulcs igénylése és beállítása

A TikTok Live kapcsolat működéséhez egy ingyenes **EulerStream** (Sign API) kulcsra van szükség:

1. Nyisd meg az **[EulerStream](https://www.eulerstream.com/)** weboldalt, és hozz létre egy ingyenes fiókot.
2. Lépj be a **Dashboard / API Keys** menüpontba, és hozz létre egy új API kulcsot.
3. Másold ki a generált kulcsot.
4. A **Stream Overlay Controller** alkalmazásban lépj a bal oldali menüben a **Beállítások** fülre.
5. Add meg a **Csatornanév** mezőben a TikTok felhasználónevedet, illeszd be a kulcsot az **EulerStream API kulcs** mezőbe, majd kattints a **Mentés** gombra *(a program titkosítva tárolja a kulcsot a gépeden)*.

---

## Bekötés TikTok Live Studio / OBS Studio alá

1. A **Beállítások** fülön másold ki a **Böngészőforrás URL**-t:
   ```text
   http://127.0.0.1.nip.io:8787/
   ```
2. A streaming szoftverben adj hozzá egy új **Böngésző (Browser Source)** forrást.
3. Illeszd be a másolt URL-t, és állítsd be a vászonnak megfelelő felbontást:
   - **Álló (9:16) közvetítéshez:** `1080 × 1920`
   - **Fekvő (16:9) közvetítéshez:** `1920 × 1080`

> [!TIP]
> Ha a modulokat külön-külön szeretnéd elhelyezni a streaming szoftverben, használd az **Overlay Galéria** kártyáin lévő **URL** másolás gombot (`/core/overlay-host.html?module=...`):
>
> | URL paraméter | Megjelenített modul |
> | :--- | :--- |
> | `?module=coins` | Csak a Top Ajándékozók ranglista |
> | `?module=likes` | Csak a Top Kedvelők ranglista |
> | `?module=alert` | Csak az animált értesítések (Alert Box) |
> | `?module=frame` | Csak az egyedi képkeret |

---

## Fejlesztőknek (Fordítás forráskódból)

**Követelmények:** Windows 10/11, .NET 10 SDK (Visual Studio 2026), Node.js 20+

1. **Klónozd a repót:**
   ```bash
   git clone https://github.com/iAmTheRealVoid/StreamOverlayController.git
   cd StreamOverlayController/StreamOverlayController
   ```

2. **Telepítsd a Node.js függőségeket:**
   ```bash
   npm install
   ```

3. **Fordítsd le és indítsd el az alkalmazást:**
   ```bash
   dotnet build -c Release
   dotnet run -c Release
   ```

### Projektstruktúra

```text
StreamOverlayController/
├── installer.iss           # Inno Setup telepítőszkript (dinamikus MyAppVersion változóval)
├── README.md
└── StreamOverlayController/
    ├── PROJECT_MAP.md      # Részletes architektúra- és fájlszintű projekt térkép
    ├── AppLocalization.cs  # Központi háromnyelvű (hu/en/de) szótár és sablonok
    ├── AssetCatalog.cs     # Ajándék- és asset-feloldó
    ├── MyInstantsService.cs# Hangeffekt kereső és letöltő
    ├── SecretStore.cs      # Titkosított kulcs-/session-tároló
    ├── tiktok-bridge.js    # Node.js TikTok Live híd
    ├── Audio/              # Helyi hanglejátszás (LocalSoundPlayer)
    ├── Engine/             # LiveEngine, Events, Server, TikTokBridgeClient
    ├── Tts/                # EdgeNeuralTtsProvider, TtsService, TtsTextProcessor, tts-dictionary.json
    ├── UI/                 # WPF nézetek, vászon szerkesztő, dialógusok, UiHelpers, UpdateCheckerDialog
    ├── Overlay/            # core/overlay-host.* és modules/{alert,coins,frame,likes}
    ├── Styles/             # OverlayTheme.xaml
    └── Assets/             # gifts.json, gift-box.json, ikonok és hangok
```

---

## Kódaláírási irányelvek (Code Signing Policy)

* Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).
* **Készítők és jóváhagyók:** A kiadásokat kizárólag a projekt karbantartója (`iAmTheRealVoid`) hagyja jóvá és készíti elő.
* **Build folyamat:** Az aláírt binárisok és telepítők automatikusan, nyilvános **GitHub Actions** munkafolyamatban készülnek közvetlenül ebből a repóból.

---

## Hozzájárulás és támogatás

A **Stream Overlay Controller** teljesen ingyenes és nyílt forráskódú projekt, amelyet szabadidőmben fejlesztek. Ha hasznosnak találod az adásaidhoz, az alábbi módokon segítheted a további fejlesztést:

* **Csillagozd be a repót** a GitHubon, hogy más streamerek is könnyebben rátaláljanak!
* **Hibajelentés és ötletek:** Ha hibát találsz vagy új funkcióra van ötleted, nyiss egy [Issue-t](https://github.com/iAmTheRealVoid/StreamOverlayController/issues).
* **Kódbeli hozzájárulás:** Szívesen fogadok Pull Requesteket (hibajavítások, új fordítások, vizuális fejlesztések).
* **Fejlesztés támogatása:** Ha szeretnéd támogatni a projektet egy kávéval, azt itt teheted meg:

[![Ko-fi](https://img.shields.io/badge/Ko--fi-Támogatás-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white)](https://ko-fi.com/iamtherealvoid)
