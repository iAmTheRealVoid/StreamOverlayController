# Stream Overlay Controller — Projekt Térkép (v1.0.5)

Ez a dokumentum összefoglalja a **Stream Overlay Controller** aktuális architektúráját, főbb moduljait és fájljait a 2026-12-31-i állapot alapján.

## Áttekintés

* **Platform:** Windows 10/11 (`.NET 10.0 WPF` + Node.js bridge)
* **Projektfájl:** `StreamOverlayController/StreamOverlayController.csproj` (`<Version>1.0.5</Version>`, `Microsoft.Web.WebView2 1.0.4402.50`, `NAudio 2.2.1`)
* **Telepítő:** Inno Setup (`installer.iss`, dinamikus `MyAppVersion` változóval)
* **Adatkönyvtár:** `%AppData%\StreamOverlayController` (beállítások, layout, saját assetek, TTS cache, titkosított kulcsok/auth mezők)
* **Méret:** 77 forrás- és konfigurációs fájl (~30 500 sor, beleértve a `gifts.json` és `gift-box.json` katalógusokat)

## Rétegek és főbb fájlok

### 1. Alkalmazás-, lokalizációs és perzisztencia-réteg

* **`Program.cs`**: Alkalmazás belépési pont (`[STAThread] Main`).
* **`GlobalUsings.cs`**: Globális névtér-aliasok (beleértve a `NAudio.Wave`, `System.Text.Json.Serialization` és `System.Windows.Media.Effects` névtereket is).
* **`AppLocalization.cs`**: Központi háromnyelvű (`hu`, `en`, `de`) szótár (`LanguageChanged` esemény, `SetLanguage`, `Get`, `GetForLang`, `Format`). Kezeli a navigációt, a galériát, a TTS feliratokat (`tts_enabled_label`, `tts_volume_label`), a teszt/előnézeti neveket (`test_viewer_name`, `test_gifter_name`, `test_follower_name`, `test_liker_name`), az alapértelmezett fejléc- és alert sablonokat (`default_header_*`, `default_tpl_gift`, `default_tpl_follow`, `default_tpl_like`), valamint a frissítő- és TikTok fiók-feliratokat.
* **`AssetCatalog.cs`**: Ajándék-katalógus és asset-feloldó (`ResolvePath`, `ResolveGiftWebUrl`, `BuildUiCatalog`, `TryGetGiftById`, `LoadFrozenBitmap`). Az `Assets/gifts.json` és `Assets/gift-box.json` állományokat használja.
* **`MyInstantsService.cs`**: Hangeffekt keresés, előhallgatás és letöltés az `Assets` könyvtárba (`SearchAsync`, `PreviewAsync`, `DownloadToAssetsAsync`).
* **`SecretStore.cs`**: Érzékeny adatok titkosított tárolása és visszafejtése (`Protect`, `Unprotect`).
* **`MainWindow.xaml` & `MainWindow.xaml.cs`**: Fő ablak (`MinWidth="850"`, `MinHeight="600"`), kapcsolatvezérlés (`StartBridgeConnectionAsync`, `StopBridgeConnection`) és `UpdateTikTokAuthUi`, moduláris `partial` fájlokra bontva:
  * **`UI/MainWindow.Tray.cs`**: rendszer tálca (`NotifyIcon`), lekerekített sötét kontextmenü (`DarkTrayMenuRenderer`), elrejtés/visszaállítás.
  * **`UI/MainWindow.Logging.cs`**: fájl- és UI-naplózás, stílusozott kategóriák, debug-szűrés.
  * **`UI/MainWindow.Localization.cs`**: `ApplyUiLanguage`, `IsAnyDefaultLocalization`, `SyncOverlayDefaultTextsToLanguage`, nyelvváltás.
* **`UI/MainWindow.Persistence.cs`**: Beállítások és vászon-profilok mentése/betöltése (`LoadSettings`, `SaveSettings`, `LoadLayout`, `SaveLayout`, `BuildDesignerLayoutData`), `SecretStore` titkosítás (`EulerApiKeyProtected`, `TikTokSessionIdProtected`), Windows auto-start regisztráció. Az `ApplySettingsToUi` és a `LoadLayout` egységesen a `UiHelpers.FormatSoundDisplayName(...)` segédmetódust használja a Gift, Follow és Like hangnevek megjelenítésére.
* **`UI/MainWindow.Canvas.cs`**: Interaktív vászonkezelés, `9:16` / `16:9` profilok, zoom, forgatás, zárolás, rétegsorrend (drag & drop), keretfeltöltés, előnézeti animációk és teszt mód. A `ResetCanvasTestState()` tiszteletben tartja az `_isCanvasLiveMode` és `_engine.HasActiveSession` állapotot, így élő adás közben nem írja felül a valós toplistát demo adatokkal.
* **`UI/Models.cs`**: `LiveState`, `LogCategory`, `TtsVoiceOption`, `LanguageOption`, `CardThemeOption`, `GiftCatalogEntry`, `ChatCommandItem`, `SourceLayerViewModel`, `AppSettings`, `BoxLayoutItem`, `DesignerLayoutData`.

### 2. Overlay, Motor és TTS réteg

* **`UI/OverlaysView.xaml` & `UI/OverlaysView.xaml.cs`**:
  * **`UI/OverlaysView.Localization.cs`**: `ApplyLanguage()`, `IsAnyDefaultValue()`, `SyncDefaultTextsToCurrentLanguage()`, `RefreshCardThemeOptions()`.
  * **`UI/OverlaysView.Preview.cs`**: `UpdateDrawerLivePreview()`, `RenderAlertTemplatePreview()`, `ApplyRankBadgeStyle()`, `ApplyCardThemeToBorder()`.
  * **`UI/OverlaysView.Audio.cs`**: hangválasztó modal, helyi hangfeltöltés és `MyInstantsService` integráció.
  * Modulgaléria (`GallerySubtitleText` jobb oldali margóval `0,3,16,0`), testreszabó fiók (`OverlayDrawerColumn` `MaxWidth="560"`, nyitott szélesség `380`), szín- és kártyatéma-választó (`RebuildColorPalettes`, `ApplyCardThemeToBorder`), alert sablonok (`default_tpl_gift`, `default_tpl_follow`, `default_tpl_like`) szövegre kötött `ToolTip`-pel és hangválasztó modal (`MyInstantsService`).
  * `ApplyLanguage()` + `IsAnyDefaultValue` (a régi `default_tpl_like` sablonokat is felismerő fallbackkel) + `SyncDefaultTextsToCurrentLanguage()` biztosítja a reset nélküli háromnyelvű frissítést.
  * `UpdateDrawerLivePreview()` és `RenderAlertTemplatePreview()` lokalizált teszt nevekkel dolgozik.
  * `CopyModuleUrl_Click()` a központi `/core/overlay-host.html?module={module}` URL-t másolja.
* **`Overlay/core/` (`overlay-host.html`, `overlay-host.css`, `overlay-host.js`)**: Központi modul-host architektúra (`mountModule`, `dispatchMessage`, `connectWebSocket`, `boot`).
* **`Overlay/modules/` (`alert`, `coins`, `frame`, `likes`)**: Önálló modul-mappák (`module.json`, `view.html`, `style.css`, `script.js`). Mindegyik modul a `window.OverlayHost.register(...)` API-n keresztül csatlakozik. A régi gyökérkönyvtári `alert-overlay.*` fájlok kikerültek.
* **`Engine/LiveEngine.cs`**: Központi motor állapotkezelés, `OverlayClient` lista, `LeaderboardsUpdated` esemény, `HasActiveSession`, `TikTokSessionId` / `TikTokTargetIdc`, `UpdateOverlayState`, `CleanupOldTtsFiles`.
* **`Engine/LiveEngine.Events.cs`**: `RegisterGift`, `RegisterFollow`, `RegisterLike`, `TriggerTestLikeMilestone`, `ResetSessionStats`, `LoadDefaultPreviewStats`, `EnqueueChatMessage` (delegál a `TtsService`-nek), `PlayAlertSoundLocallyIfNoClient`, `BroadcastLeaderboards`, `BroadcastStateSnapshot`.
* **`Engine/LiveEngine.Server.cs`**: Helyi HTTP + WebSocket szerver (`http://127.0.0.1.nip.io:8787/`), gyökérútvonal-átirányítás `/core/overlay-host.html`-re, `BuildModulesJsonAsync`, `HandleWebSocketClientAsync`, `RunBridgeAsync`.
* **`TikTok/TikTokBridgeClient.cs`**: A Node.js híd C# kliense (`BridgeEventPayload`, `RunAsync`, `HandleStdoutLine`, `IsNodeAvailable`, `HasBridgeDependencies`, `Stop`), eseményekkel: `StatusChanged`, `SessionRoomChanged`, `ChatReceived`, `GiftReceived`, `FollowReceived`, `LikeReceived` (támogatja a `silent` jelzőt is) és `SystemEventReceived`.
* **`Tts/ITtsProvider.cs` & `Tts/EdgeNeuralTtsProvider.cs`**: Edge Neural TTS WebSocket kliens (`SynthesizeMp3Async`, `GenerateSecMsGec`, `FormatRatePercent`, `FormatPitchHz`), `500 ms` minimális kérési köz és `4` próbálkozásos `429` backoff (`1200 / 2500 / 4500 ms` + véletlen jitter).
* **`UI/TtsView.xaml` & `.cs`**: Önálló **TTS** menüpont (Edge Neural hang-/sebesség-/magasság-/hangerő vezérlők, élő tesztmező, anti-spam & szótár összegzés, valamint élő TTS üzenetlista `Mind`/`Felolvasva`/`Szűrve` szűrőkkel és 1 kattintásos `🔇` némítással).
* **`UI/TtsBlocklistDialog.cs`**: Sötét modal szerkesztő a `%AppData%\StreamOverlayController\tts-blocklist.json` fájlhoz (cooldown, duplikáció, auto-mute paraméterek, tiltott/pontos szavak, némított felhasználók és aktív ideiglenes auto-mute lista feloldással / végleges némítással).
* **`UI/TtsDictionaryDialog.cs`**: Sötét modal szerkesztő a `%AppData%\StreamOverlayController\tts-dictionary.json` fájlhoz (nagyító ikonnal és lokalizált helyőrzővel ellátott keresőmező, hozzáadás/szerkesztés, `▶` meghallgatás, törlés és élő mentés).
* **`Tts/TtsService.cs`**: Különválasztott TTS sor- és lejátszáskezelő (`TtsQueueItem`, `TtsActivityItem`, `UpdateSettings`, `EnqueueChat`, `WorkerLoopAsync`), `TtsSpamFilter` integrációval, `ActivityRecorded` eseménnyel és opcionális `onFiltered` visszahívással.
* **`Tts/TtsSpamFilter.cs` & `Tts/tts-blocklist.json`**: Élőben újratöltődő (`%AppData%\StreamOverlayController\tts-blocklist.json`) TTS anti-spam szűrő (`5 mp` per-user cooldown, `15 mp` duplikáció-szűrés globálisan >= 8 karakternél, szó-/szótag-flood tiltás, nem-latin írásjelek/szimbólumok blokkolása, trágárság-szűrő, `3` szabálysértés / `120 mp` után `300 mp` auto-mute, tiltott becenevek cseréje `"néző"`-re). A szűrt üzenetek UI nélkül `%AppData%\StreamOverlayController\logs\tts_filter_YYYY-MM-DD.log` fájlba kerülnek.
* **`Tts/TtsTextProcessor.cs` & `Tts/tts-dictionary.json`**: Különválasztott szövegfeldolgozó (`NormalizeConfusableText` díszített/fordított ékezetes/skandináv/small caps/görög-cirill/inline leetspeak normalizálással, `CleanNameForSpeech` `userId` fallbackkel, CamelCase szétválasztással és gúny-kisnagybetű kezeléssel, `GuessHungarianNakNek`, `SanitizeForSpeech` kontextuális `nm` kezeléssel, valamint bővített gaming/stream szótárral).
* **`Audio/LocalSoundPlayer.cs`**: Helyi MP3/audio lejátszás (`PlayMp3BytesAsync`, `PlayAudioFileAsync`).

### 3. TikTok Live híd (`tiktok-bridge.js` & `package.json`)

* **Szoba-feloldás és újracsatlakozás:** `checkLiveFromWeb`, `createClient(hooks)`, `isSignError`, `getBackoffMs`, `shutdown`.
* **Eseménykezelés:** `extractUser`, `extractGiftImage`, `emitGift`, `handleGift`, `emitStatus`.
* **Naplózás:** Szűrt `dbg(tag, data)` segédfüggvény.

### 4. Dialógusok és stílusok

* **`UI/CustomColorPickerDialog.cs`**: Egyedi HSV/Hex színválasztó dialógus.
* **`UI/CustomFilePickerDialog.cs`**: Lokalizált, sötét témájú fájlválasztó dialógus.
* **`UI/TikTokLoginDialog.xaml` & `.cs`**: WebView2 alapú TikTok bejelentkezési ablak.
* **`UI/UpdateCheckerDialog.cs`**: Háttérben és kézileg is futtatható GitHub release frissítő (`CheckInBackgroundAsync`, `CheckManuallyAsync`, `StartUpdateAsync`, `/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS`).
* **`UI/UiHelpers.cs`**: Közös szín-, brush- (`CreateFrozenBrush`), font-, gomb-, asset-segédfüggvények, `CreateDarkDialogShell(...)` (egységes sötét `WindowChrome` dialóguskeret átméretezhetőséggel), `JsonReadOptions` / `JsonWriteOptions`, `GetAppDataDir()`, `WriteFileAtomic(...)`, `ResolveTtsConfigPath(...)`, valamint `FormatSoundDisplayName(string? url)`.
* **`Styles/OverlayTheme.xaml`**: Központi XAML stílusok és témák (`PART_EditableTextBox`-szal kibővített sötét `ComboBox`, letiltott állapotú megjelenítés, lekerekített `MiniIconButtonStyle`).

## Kiadási megjegyzések (v1.0.5)

* **Verziószinkron:** A `StreamOverlayController.csproj`, a `README.md`, a `PROJECT_MAP.md` és az `installer.iss` (`MyAppVersion`) össze van hangolva a `v1.0.5` kiadáshoz (`game-actions.json` kizárva a telepítőből és a `.gitignore`-ból).
* **Önálló TTS menüpont és szerkesztők:** A TTS vezérlők külön **TTS** oldalsó menüpontba kerültek (`UI/TtsView.xaml`), élő üzenetlistával (`Mind` / `Felolvasva` / `Szűrve`) és 1 kattintásos `🔇` némítással. A **Tiltólista & Némítottak** (`TtsBlocklistDialog`) és a **Kiejtési szótár** (`TtsDictionaryDialog`, nagyító ikonnal és lokalizált helyőrzővel ellátott keresősávval) egységes sötét `WindowChrome` fejlécet kapott (`UiHelpers.CreateDarkDialogShell`).
* **TTS anti-spam pajzs és hangolás:** Élőben újratöltődő `TtsSpamFilter` (`tts-blocklist.json`), Unicode/hasonmás/becenév-normalizálás `userId` fallbackkel, domain-pont kimondás, kontextusfüggő `nm`, valamint Edge TTS `429` exponenciális backoff.
* **Játékvezérlés (GameControl) és anti-cheat védelem:** Nézői eseményekre kötött billentyűzet-/egér-műveletsorok ellentétes mozgásgombok kezelésével és élő `/game-guide.html` overlay-jel. Alapértelmezés szerint minden indításkor kikapcsolva indul (`Enabled = false`), kikapcsolva nulla Win32 hookkal, és kernel anti-cheat folyamat fókuszba kerülésekor automatikusan blokkolja az inputot és leállítja magát.
* **TikTok LIVE Studio ellenőrzés-figyelő:** Inkrementális `LS-renderer*.log` figyelés (`TikTokStudioWatcher`), fókuszlopás nélküli 5 perces riasztó ablak (`StudioAlertWindow`) + `NAudio` hangjelzés, manuális tesztgomb a Beállításokban, valamint UI nélküli háttérnaplózás (`studio_watcher_*.log`, `bridge_events_*.log`, `tts_filter_*.log`).
* **Moduláris felépítés és lokalizáció:** Külön `GameControl/`, `TikTok/`, `Engine/`, `Tts/` mappák, partial bontású `MainWindow.*` és `OverlaysView.*` fájlok, közös `UiHelpers` és `GlobalUsings`, valamint egységes `hu`/`en`/`de` lokalizáció.

### 5. Játékvezérlés és élő Útmutató overlay (2026-12-29)

* **`GameControl/GameControlModels.cs`**: Játékvezérlési szabályok és konfiguráció modelljei (`game-actions.json`).
* **`GameControl/GameInputController.cs`**:
  * **Ellentétes mozgásgombok automatikus kezelése (`ExpandWithOpposingMovementKeys`)**: ellentétes irányok (`W`↔`S`, `A`↔`D`, nyílbillentyűk) automatikus párosítása a tiltott/felengedett gombok közé.
  * **Fizikai állapotkövetés (`_physicalKeyDown`, `_physicalMouseDown`)**: alacsony szintű hookban követett valós gombállapotok.
  * **Szintetikus felengedés és visszaállítás (`ReleaseAndCapturePhysicalInputs`)**: akció előtt `KEYUP`-ot küld az ütköző nyomva tartott gombokra, normál befejezéskor pedig visszanyomja azokat.
* **`GameControl/GameActionService.cs`**: A tiltás aktiválása után engedi fel a nyomva tartott gombokat (`20 ms` várakozással az akció lépései előtt), és saját `BuildGameGuidePayload()` metódussal, valamint `ConfigChanged` / `RuleTriggered` eseményekkel szolgálja ki az élő útmutató overlay-t. Biztonsági okokból indításkor mindig kikapcsolva indul (`GameControlStorage.Load` → `Enabled = false`), a Win32 billentyűzet-/egér-hookokat csak aktív állapotban telepíti (`SyncHooksToEnabledState`), és védett anti-cheat folyamat észlelésekor (`GameInputController.TryGetProtectedAntiCheatProcess`) automatikusan blokkolja az inputot és leállítja magát.
* **`UI/GameControlView.xaml` & `.cs` (`MainWindow.xaml.cs` bekötés)**: Teljesen lokalizált (`hu`/`en`/`de`, `ApplyLanguage()`) Játékvezérlés felület (`Típus` / `Billentyű` fejléces szerkeszthető műveletsor, fagyasztott brush-ok, `MiniIconButtonStyle` inaktív szürke tiltott állapottal, `ActionButtonStyle` a lista-teszt gombokon), valamint Útmutató overlay vezérlősáv téma-választóval (`Glass`, `Sötét`, `Neon`, `Átlátszó`), `URL másolása` és `Megnyitás` gombbal.
* **`Overlay/game-guide.html`, `game-guide.css`, `game-guide.js`**:
  * Külön böngészőforrás URL: `http://127.0.0.1.nip.io:8787/game-guide.html?theme=glass` (`theme=glass|dark|neon|transparent`, opcionális `&keys=1`, `&title=...`).
  * Valós idejű WebSocket frissítés (`game_guide`) és esemény-villanás (`game_guide_trigger`).
  * A `.guide-state` (`AKTÍV` / `SZÜNET`) minden témánál el van rejtve; `transparent` módban a sor-dobozok, keretek, elválasztó vonal és állapotpont nélkül, csak a cím, badge-ek és szövegek jelennek meg (szövegárnyékkal és villanáskor narancs izzással).
* **`Engine/LiveEngine.cs` & `Engine/LiveEngine.Server.cs`**: `GetGameGuideUrl(string theme = "glass")` és `GET /api/game-guide` végpont (delegál a `GameActionService.BuildGameGuidePayload()` metódusnak).

### 6. TikTok LIVE Studio ellenőrzés-figyelés és rendszerlogolás (2026-12-30)

A TikTok LIVE Studio `LS-renderer.YYYY-MM-DD.log` naplóiban az inaktivitási ellenőrzés az alábbi sorokkal jelenik meg (kb. 5 perces időablakkal a felfüggesztésig):

* `received IMMsgAccessControl msg` (elsődleges jelzés)
* `"WebcastAccessControlMessage": <n>` (perces `[im]` összefoglalóban)
* `[end live]: room suspended` / `%ROOMIMCM_2: Room finished by admin, reason number: ,3` (időtúllépés / leállítás)

Implementált komponensek:

* **`TikTok/TikTokStudioWatcher.cs`**:
  * Alapértelmezés szerint a `%AppData%\TikTok LIVE Studio\logs` könyvtárból kizárólag a legfrissebb `LS-renderer*.log` fájlt figyeli inkrementálisan (2 mp-es ciklus, `FileShare.ReadWrite | FileShare.Delete`).
  * Indításkor EOF-ra ugrik (nincs téves riasztás régi logokból), támogatja a logrotációt és a csonkolást.
  * 60 mp-es cooldownnal figyeli a `received IMMsgAccessControl msg` és a `>0` darabszámú `"WebcastAccessControlMessage"` előfordulásokat (`VerificationDetected`), valamint a `[end live]: room suspended` sort (`RoomSuspendedDetected`).
  * A nyers találatokat `%AppData%\StreamOverlayController\logs\studio_watcher_YYYY-MM-DD.log` fájlba írja.
* **`UI/StudioAlertWindow.cs`**:
  * `Topmost`, fókuszlopás nélküli (`ShowActivated = false`, `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) piros riasztó sáv 5 perces visszaszámlálóval és bezáró gombbal; a Beállításokban `TestStudioAlertButton` gombbal kézileg is tesztelhető.
  * Memóriából generált 3-as hangjelzés (`NAudio`), TTS-től és hálózattól függetlenül.
* **`tiktok-bridge.js` & `TikTok/TikTokBridgeClient.cs`**:
  * Rendszerszintű / moderációs `Webcast` események (`ACCESS_CONTROL`, `ACCESS_RECALL`, `IN_ROOM_BANNER`, `CONTROL_MESSAGE`, `SYSTEM`, `ROOM_VERIFY`, `NOTICE`, `PERCEPTION`, `TOAST`, `MSG_DETECT`, `BOTTOM_MESSAGE`, `UNAUTHORIZED_MEMBER`, `ROOM_MESSAGE`, `ROOM_NOTIFY`, `PARTNERSHIP_PUNISH`, `GUIDE`, `CAPSULE`) és nem-szűrt `DECODED_DATA` üzenetek továbbítása `sys_event` típusként (`SystemEventReceived`).
  * `Engine/LiveEngine.cs`: `BridgeSystemEventReceived` és `AccessControlAlertDetected` események.
  * `MainWindow.xaml.cs`: a `sys_event` adatok UI nélküli naplózása `%AppData%\StreamOverlayController\logs\bridge_events_YYYY-MM-DD.log` fájlba; közös 60 mp-es cooldown a `TikTokStudioWatcher` és a bridge alapú riasztások között.

## Tervezett fejlesztések

* Dinamikus `SidebarColumn` szélesség hosszabb nyelvekhez (pl. német `Einstellungen`) és a Vászon felső eszköztárának reszponzív igazítása minimális ablakméretnél.
* Közvetlen OBS RTMP streaming támogatás dokumentálása / használata Stream Key jogosultság esetén.