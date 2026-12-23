# Stream Overlay Controller — Projekt Térkép (v1.0.4)

Ez a dokumentum összefoglalja a **Stream Overlay Controller** aktuális architektúráját, főbb moduljait és fájljait a 2026-12-23-i projektindex és a kiadás előtti UI/UX finomítások alapján.

## Áttekintés

* **Platform:** Windows 10/11 (`.NET 10.0 WPF` + Node.js bridge)
* **Projektfájl:** `StreamOverlayController/StreamOverlayController.csproj` (`<Version>1.0.4</Version>`, `Microsoft.Web.WebView2 1.0.4402.50`, `NAudio 2.2.1`)
* **Telepítő:** Inno Setup (`installer.iss`, dinamikus `MyAppVersion` változóval)
* **Adatkönyvtár:** `%AppData%\StreamOverlayController` (beállítások, layout, saját assetek, TTS cache, titkosított kulcsok/auth mezők)
* **Méret:** 57 forrás- és konfigurációs fájl (~25 585 sor, beleértve a `gifts.json` és `gift-box.json` katalógusokat)

## Rétegek és főbb fájlok

### 1. Alkalmazás-, lokalizációs és perzisztencia-réteg

* **`Program.cs`**: Alkalmazás belépési pont (`[STAThread] Main`).
* **`GlobalUsings.cs`**: Globális névtér-aliasok.
* **`AppLocalization.cs`**: Központi háromnyelvű (`hu`, `en`, `de`) szótár (`LanguageChanged` esemény, `SetLanguage`, `Get`, `GetForLang`, `Format`). Kezeli a navigációt, a galériát, a TTS feliratokat (`tts_enabled_label`, `tts_volume_label`), a teszt/előnézeti neveket (`test_viewer_name`, `test_gifter_name`, `test_follower_name`, `test_liker_name`), az alapértelmezett fejléc- és alert sablonokat (`default_header_*`, `default_tpl_gift`, `default_tpl_follow`, `default_tpl_like`), valamint a frissítő- és TikTok fiók-feliratokat.
* **`AssetCatalog.cs`**: Ajándék-katalógus és asset-feloldó (`ResolvePath`, `ResolveGiftWebUrl`, `BuildUiCatalog`, `TryGetGiftById`, `LoadFrozenBitmap`). Az `Assets/gifts.json` és `Assets/gift-box.json` állományokat használja.
* **`MyInstantsService.cs`**: Hangeffekt keresés, előhallgatás és letöltés az `Assets` könyvtárba (`SearchAsync`, `PreviewAsync`, `DownloadToAssetsAsync`).
* **`SecretStore.cs`**: Érzékeny adatok titkosított tárolása és visszafejtése (`Protect`, `Unprotect`).
* **`MainWindow.xaml` & `MainWindow.xaml.cs`**: Fő ablak (`MinWidth="850"`, `MinHeight="600"`), rendszer tálca (`SystemTrayIcon`), stílusozott log-kategóriák, kapcsolatvezérlés (`StartBridgeConnectionAsync`, `StopBridgeConnection`), `ApplyUiLanguage`, `IsAnyDefaultLocalization`, `SyncOverlayDefaultTextsToLanguage` és `UpdateTikTokAuthUi`.
* **`UI/MainWindow.Persistence.cs`**: Beállítások és vászon-profilok mentése/betöltése (`LoadSettings`, `SaveSettings`, `LoadLayout`, `SaveLayout`, `BuildDesignerLayoutData`), `SecretStore` titkosítás (`EulerApiKeyProtected`, `TikTokSessionIdProtected`), Windows auto-start regisztráció. Az `ApplySettingsToUi` és a `LoadLayout` egységesen a `UiHelpers.FormatSoundDisplayName(...)` segédmetódust használja a Gift, Follow és Like hangnevek megjelenítésére.
* **`UI/MainWindow.Canvas.cs`**: Interaktív vászonkezelés, `9:16` / `16:9` profilok, zoom, forgatás, zárolás, rétegsorrend (drag & drop), keretfeltöltés, előnézeti animációk és teszt mód. A `ResetCanvasTestState()` tiszteletben tartja az `_isCanvasLiveMode` és `_engine.HasActiveSession` állapotot, így élő adás közben nem írja felül a valós toplistát demo adatokkal.
* **`UI/Models.cs`**: `LiveState`, `LogCategory`, `TtsVoiceOption`, `LanguageOption`, `CardThemeOption`, `GiftCatalogEntry`, `ChatCommandItem`, `SourceLayerViewModel`, `AppSettings`, `BoxLayoutItem`, `DesignerLayoutData`.

### 2. Overlay, Motor és TTS réteg

* **`UI/OverlaysView.xaml` & `UI/OverlaysView.xaml.cs`**:
  * Modulgaléria (`GallerySubtitleText` jobb oldali margóval `0,3,16,0`), testreszabó fiók (`OverlayDrawerColumn` `MaxWidth="560"`, nyitott szélesség `380`), szín- és kártyatéma-választó (`RebuildColorPalettes`, `ApplyCardThemeToBorder`), alert sablonok (`default_tpl_gift`, `default_tpl_follow`, `default_tpl_like`) szövegre kötött `ToolTip`-pel, hangválasztó modal (`MyInstantsService`), TTS vezérlők (`UpdateTtsControlsEnabledState`).
  * `ApplyLanguage()` + `IsAnyDefaultValue` (a régi `default_tpl_like` sablonokat is felismerő fallbackkel) + `SyncDefaultTextsToCurrentLanguage()` biztosítja a reset nélküli háromnyelvű frissítést.
  * `UpdateDrawerLivePreview()` és `RenderAlertTemplatePreview()` lokalizált teszt nevekkel dolgozik.
  * `CopyModuleUrl_Click()` a központi `/core/overlay-host.html?module={module}` URL-t másolja.
* **`Overlay/core/` (`overlay-host.html`, `overlay-host.css`, `overlay-host.js`)**: Központi modul-host architektúra (`mountModule`, `dispatchMessage`, `connectWebSocket`, `boot`).
* **`Overlay/modules/` (`alert`, `coins`, `frame`, `likes`)**: Önálló modul-mappák (`module.json`, `view.html`, `style.css`, `script.js`). Mindegyik modul a `window.OverlayHost.register(...)` API-n keresztül csatlakozik. A régi gyökérkönyvtári `alert-overlay.*` fájlok kikerültek.
* **`Engine/LiveEngine.cs`**: Központi motor állapotkezelés, `OverlayClient` lista, `LeaderboardsUpdated` esemény, `HasActiveSession`, `TikTokSessionId` / `TikTokTargetIdc`, `UpdateOverlayState`, `CleanupOldTtsFiles`.
* **`Engine/LiveEngine.Events.cs`**: `RegisterGift`, `RegisterFollow`, `RegisterLike`, `TriggerTestLikeMilestone`, `ResetSessionStats`, `LoadDefaultPreviewStats`, `EnqueueChatMessage` (delegál a `TtsService`-nek), `PlayAlertSoundLocallyIfNoClient`, `BroadcastLeaderboards`, `BroadcastStateSnapshot`.
* **`Engine/LiveEngine.Server.cs`**: Helyi HTTP + WebSocket szerver (`http://127.0.0.1.nip.io:8787/`), gyökérútvonal-átirányítás `/core/overlay-host.html`-re, `BuildModulesJsonAsync`, `HandleWebSocketClientAsync`, `RunBridgeAsync`.
* **`Engine/TikTokBridgeClient.cs`**: A Node.js híd C# kliense (`BridgeEventPayload`, `RunAsync`, `HandleStdoutLine`, `IsNodeAvailable`, `HasBridgeDependencies`, `Stop`), eseményekkel: `StatusChanged`, `SessionRoomChanged`, `ChatReceived`, `GiftReceived`, `FollowReceived`, `LikeReceived` (támogatja a `silent` jelzőt is).
* **`Tts/ITtsProvider.cs` & `Tts/EdgeNeuralTtsProvider.cs`**: Edge Neural TTS WebSocket kliens (`SynthesizeMp3Async`, `GenerateSecMsGec`, `FormatRatePercent`, `FormatPitchHz`).
* **`Tts/TtsService.cs`**: Különválasztott TTS sor- és lejátszáskezelő (`TtsQueueItem`, `ConcurrentQueue`, `UpdateSettings`, `EnqueueChat`, `WorkerLoopAsync`).
* **`Tts/TtsTextProcessor.cs` & `Tts/tts-dictionary.json`**: Különválasztott szövegfeldolgozó (`GetDictionary` automatikus fájl-újratöltéssel, `CleanNameForSpeech`, `GuessHungarianNakNek`, `SanitizeForSpeech`).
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
* **`UI/UiHelpers.cs`**: Szín-, brush-, font-, gomb-, asset-segédfüggvények, valamint a `FormatSoundDisplayName(string? url)` hangfájlnév-formázó (`Uri.UnescapeDataString`, `mi_` előtag és kiterjesztés levágása, `_` cseréje szóközre).
* **`Styles/OverlayTheme.xaml`**: Központi XAML stílusok és témák.

## Kiadási megjegyzések (v1.0.4)

* **Verziószinkron:** A `StreamOverlayController.csproj` és az `installer.iss` (`MyAppVersion`) össze van hangolva a `v1.0.4` kiadáshoz.
* **UI/UX finomítások:** Szélesített `OverlaysView` testreszabó fiók (`380` px, `MaxWidth="560"`), `ToolTip` a sablon-mezőkön, `GallerySubtitleText` jobb margó (`0,3,16,0`), valamint kisebb főablak-minimum (`MinWidth="850"`).
* **Tervezett javítás (v1.0.5):** Dinamikus `SidebarColumn` szélesség hosszabb nyelvekhez (pl. német `Einstellungen`) és a Vászon felső eszköztárának reszponzív igazítása minimális ablakméretnél.