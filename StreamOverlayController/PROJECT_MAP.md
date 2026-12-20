# Stream Overlay Controller — Projekt Térkép (v1.0.2)

Ez a dokumentum összefoglalja a **Stream Overlay Controller** aktuális architektúráját, főbb moduljait és a `v1.0.2` kiadásban érintett viselkedéseket.

## Áttekintés

- **Platform:** Windows 10/11 (.NET 10.0 WPF + Node.js bridge)
- **Telepítő:** Inno Setup (`installer.iss` -> `StreamOverlayController-Setup-v1.0.2.exe`)
- **Adatkönyvtár:** `%AppData%\StreamOverlayController` (beállítások, layout, saját assetek, TTS cache, titkosított kulcsok/auth mezők)

## Rétegek és főbb fájlok

### 1. Alkalmazás- és perzisztencia-réteg
- **`MainWindow.xaml.cs`**: Fő ablak, esemény-összekötés, log-szűrés és a TikTok fiók UI állapotának kezelése.
- **`MainWindow.Persistence.cs`**: Beállítások és vászon-profilok mentése/betöltése, `SecretStore` titkosítás, Windows auto-start regisztráció.
- **`Models.cs`**: `LiveState`, `AppSettings`, `BoxLayoutItem`, `DesignerLayoutData` és UI modellek.

### 2. Overlay és TTS réteg
- **`UI/OverlaysView.xaml.cs`**: Modulgaléria, testreszabó fiók, alert sablonok, hangválasztó (`MyInstantsService`), TTS hang/sebesség/hangszín/hangerő vezérlés.
- **`Engine/LiveEngine.Server.cs`**: Helyi HTTP + WebSocket szerver (`http://127.0.0.1.nip.io:8787/`), `RunBridgeAsync`, környezeti változók átadása (`EULERSTREAM_API_KEY`, `APP_LANG`, opcionálisan `TIKTOK_SESSION_ID` / `TIKTOK_TARGET_IDC`), `stderr` és `RoomId`-alapú session-nullázás.

### 3. TikTok Live híd (`tiktok-bridge.js`)
- **Szoba-feloldás és fallback:** Elsődleges webes `/live` lekérés rövid időkorláttal, blokkolt/kihívásos válasz esetén connector-fallback és korai `STREAM_END` / `DISCONNECTED` / `10002` védelem.
- **Cooldown:** `STREAM_END_COOLDOWN_MS` védi az újracsatlakozást az élő adás leállítása után.
- **Naplózás:** A zajos `[debug:web]` és kapcsolódási debug kimenet `BRIDGE_DEBUG` mögé van szűrve; a normál `stdout` események (`status`, `chat`, `gift`, `follow`, `like`, `error`) maradnak tisztán.

## Állapot-megjegyzések a v1.0.2 kiadáshoz

- **TikTok Fiók (WebView2):** A bejelentkezési flow a UI-ban átmenetileg inaktív/tesztelés alatt áll, a csatornakapcsolat bejelentkezés nélkül működik.
- **Logolás:** A `logs/events_*.log` és `logs/bridge_debug_*.log` fájlok szétválasztva tartják a normál eseményeket és a diagnosztikát.
- **Eltávolítás:** Az `installer.iss` alapértelmezés szerint megőrzi a `%AppData%\StreamOverlayController` tartalmát, külön megerősítés esetén törli.