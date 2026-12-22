# Stream Overlay Controller — Projekt Térkép (v1.0.3)

Ez a dokumentum összefoglalja a **Stream Overlay Controller** aktuális architektúráját, főbb moduljait és a `v1.0.3` kiadásban érintett viselkedéseket.

## Áttekintés

* **Platform:** Windows 10/11 (.NET 10.0 WPF + Node.js bridge)
* **Telepítő:** Inno Setup (`installer.iss` -> `StreamOverlayController-Setup-v1.0.3.exe`)
* **Adatkönyvtár:** `%AppData%\StreamOverlayController` (beállítások, layout, saját assetek, TTS cache, titkosított kulcsok/auth mezők)

## Rétegek és főbb fájlok

### 1. Alkalmazás- és perzisztencia-réteg

* **`MainWindow.xaml.cs`**: Fő ablak, esemény-összekötés, log-szűrés és a TikTok fiók UI állapotának kezelése.
* **`MainWindow.Persistence.cs`**: Beállítások és vászon-profilok mentése/betöltése, `SecretStore` titkosítás, Windows auto-start regisztráció.
* **`UI/MainWindow.Canvas.cs`**: Interaktív vászonkezelés, előnézeti animációk és teszt mód. A `ResetCanvasTestState()` tiszteletben tartja az aktív élő adást (`_engine.HasActiveSession`), így net-szakadás vagy újracsatlakozás közben nem írja felül a valós toplistát demo adatokkal.
* **`UI/Models.cs`**: `LiveState`, `AppSettings`, `BoxLayoutItem`, `DesignerLayoutData` és UI modellek.

### 2. Overlay, Motor és TTS réteg

* **`UI/OverlaysView.xaml.cs`**: Modulgaléria, testreszabó fiók, alert sablonok, hangválasztó (`MyInstantsService`), TTS hang/sebesség/hangszín/hangerő vezérlés.
* **`Engine/LiveEngine.cs`**: Központi motor állapotkezelés, klienslista, overlay szinkronizálás, TTS beállítások. Tartalmazza a `HasActiveSession` ellenőrzést (`_lastRoomId` alapján) a session-adatok megőrzéséhez.
* **`Engine/LiveEngine.Events.cs`**:
  * **Lájkszámláló (`RegisterLike`):** A TikTok kötegelve küldött lájkjait a `totalLikeCount` különbségével (`diff` logika) szinkronizálja, észszerű ugrásvédelemmel, így az egyéni toplista pontosan követi az adás összértékét.
  * **TTS névszűrés és ragozás (`CleanNameForSpeech`, `GuessHungarianNakNek`):** Eltávolítja az emojikat, speciális karaktereket és a számokat a feladó és a címzett nevéből is (üres/csak számos név esetén `"néző"`/`"nézőnek"` fallback). A `GuessHungarianNakNek` magánhangzó-harmónia alapján választja ki a `-nak` / `-nek` ragot (alapértelmezett fallback: `"nek"`).
  * **TTS szövegtisztítás és szleng-szótár (`SanitizeForSpeech`, `SpeechReplacements`):** Eltávolítja a linkeket, emojikat és kóbor `@` jeleket; lerövidíti a hosszú nevetéseket (`haha`, `hehe`, `hihi`), törli az `xd`/`xdd`/`xddd` kifejezéseket (`lol` marad); kibontja a chat rövidítéseket és magyarosítja a gaming szavakat (beleértve a ragozott alakokat is, pl. `r6`, `r6zol`, `r6ozol`, `r6ra`, `r6ot`); összevonja az ismétlődő írásjeleket (max. 1) és a betűismétléseket (max. 2); maximum 160 karakterben korlátozza a szöveget.
  * **Változatos felvezetők és válasz-formázás (`EnqueueChatMessage`, `TtsQueueItem`):** Az üzenet eleji `@felhasználó` esetén válasz-formázást használ (`"válaszolja/üzeni ...-nak/-nek"`). Kérdéseknél és normál üzeneteknél változatos sablonokból választ, ha pedig ugyanaz a néző ír 20 másodpercen belül, elhagyja a név ismétlését. A felvezető és az üzenet közé `||BREAK||` elválasztó kerül, és a kész szöveg a `TtsQueueItem.SpokenText` mezőjén keresztül jut el a `TtsWorkerLoopAsync`-ba.
  * **Újracsatlakozási burst védelem:** Az `online` állapot utáni első 3 másodpercben (`_lastOnlineAtUtc`) a várólista maximum **2 üzenetre** korlátozódik (`isReconnectBurst`), így újracsatlakozáskor csak a legutolsó 2 chatüzenetet olvassa fel; normál működés közben marad a 25-ös limit.
* **`Tts/EdgeNeuralTtsProvider.cs`**: Microsoft Edge Neural TTS WebSocket kliens. Mivel az Edge végpont nem támogatja az SSML `<break>` taget, a `SynthesizeSingleAttemptAsync` az XML-escape után a `||BREAK||` jelölőt szóközre cseréli (a felvezetők végén lévő kettőspont természetes szünetet biztosít).
* **`Engine/LiveEngine.Server.cs`**: Helyi HTTP + WebSocket szerver (`http://127.0.0.1.nip.io:8787/`), `RunBridgeAsync`, környezeti változók átadása (`EULERSTREAM_API_KEY`, `APP_LANG`, opcionálisan `TIKTOK_SESSION_ID` / `TIKTOK_TARGET_IDC`), `stderr`, `_lastOnlineAtUtc` frissítés, `payload.UserId` átadása az `EnqueueChatMessage`-nek és `RoomId`-alapú session-nullázás (ugyanarra a `RoomId`-ra visszacsatlakozva megőrzi a statisztikákat).

### 3. TikTok Live híd (`tiktok-bridge.js`)

* **Szoba-feloldás és újracsatlakozás:** Egyszerűsített, stabilabb felépítés (`checkLiveFromWeb`, `createClient(hooks)`), aláírási hibák felismerése (`isSignError`) és adaptív visszalépés (`getBackoffMs`).
* **Lájk esemény leképezés:** Az új TikTok Live API payload szerkezethez igazítva (`data.count` és `data.total` mezők olvasása, fallback-kel a korábbi `likeCount` / `totalLikeCount` nevekre).
* **Naplózás:** A diagnosztikai kimenet a `dbg(tag, data)` segédfüggvényen keresztül szűrve van; a normál `stdout` események (`status`, `chat`, `gift`, `follow`, `like`, `error`) maradnak tisztán.

## Állapot-megjegyzések a v1.0.3 kiadáshoz

* **Neural TTS finomhangolás:** A szövegfelolvasó alapfunkciói (név- és szövegtisztítás, `@válasz` kezelés, burst védelem) élesben működnek. A kiejtési kivételek, gaming szleng- és rövidítés-szótár (`SpeechReplacements`), valamint a természetes hangzás finomhangolása folyamatos fejlesztés alatt áll a valós élő adások tapasztalatai alapján.
* **TikTok Fiók (WebView2):** A bejelentkezési flow a UI-ban átmenetileg inaktív/tesztelés alatt áll, a csatornakapcsolat bejelentkezés nélkül működik.
* **Logolás:** A `logs/events_*.log` és `logs/bridge_debug_*.log` fájlok szétválasztva tartják a normál eseményeket és a diagnosztikát; a `[LIKE-DEBUG]` és `[RAW-LIKE]` diagnosztikai naplók kikerültek a végleges kiadásból.
* **Eltávolítás:** Az `installer.iss` alapértelmezés szerint megőrzi a `%AppData%\StreamOverlayController` tartalmát, külön megerősítés esetén törli.