# StreamOverlayController — PROJECT_MAP

## 1. Architektúra (Adat- és Eseményáramlás)
1. TikTok kapcsolat: `tiktok-bridge.js` (Node.js) -> stdout JSON sorok (`roomId`-val) -> `LiveEngine.Server.cs` (`HandleBridgeStdoutLine`)
2. Eseményfeldolgozás: `LiveEngine.Events.cs` (`RegisterGift`, `RegisterFollow`, `RegisterLike`, `EnqueueChatMessage`) -> állapot, ranglista, TTS sor (`isTest` szűréssel)
3. Overlay kommunikáció: `LiveEngine.Server.cs` (helyi `HttpListener` + WebSocket `Outbox` csatorna) -> `Overlay/alert-overlay.js`
4. Asztali vezérlő (WPF): `MainWindow` (partial: `.xaml.cs`, `.Canvas.cs`, `.Persistence.cs`) + `OverlaysView` -> `LiveEngine` metódusok (`UpdateOverlayState`, `UpdateTtsSettings`, stb.)

## 2. Fájlok és felelősségek

### Belépési pont és alapok
- `Program.cs` — Alkalmazás indítás (`Main`) + single-instance `Mutex` védelem (`Global\StreamOverlayController_SingleInstance_Mutex`).
- `GlobalUsings.cs` — Globális névterek / típus aliasok.
- `AppLocalization.cs` — HU/EN/DE fordítások (`Get`, `Format`, `SetLanguage`).
- `AssetCatalog.cs` — `Assets/` és `gifts.json` feloldás (`ResolveGiftWebUrl`, `TryGetGiftById`, `BuildUiCatalog`, `LoadFrozenBitmap`).
- `SecretStore.cs` — API kulcs DPAPI titkosítás (`Protect`, `Unprotect`).
- `MyInstantsService.cs` — Hangeffekt keresés, előnézet és letöltés az `Assets/` mappába.

### Engine (Háttérmotor)
- `Engine/LiveEngine.cs` — Fő állapot (`_userCoins`, `_userLikes`, `_userAvatars`, `_lastFollowAlertAt`, `_lastGiftAlertAt`), TTS sor, `UpdateOverlayState`, `NormalizeAssetUrl`, `CleanupOldTtsFiles`.
- `Engine/LiveEngine.Events.cs` — Eseményregisztráció (`RegisterGift/Follow/Like`, `isTest` védelemmel), `TriggerTestLikeMilestone`, ranglista-összeállítás, `ResetSessionStats`, `GetCustomLikeSoundUrl`, TTS worker ciklus.
- `Engine/LiveEngine.Server.cs` — `HttpListener` + WebSocket szerver (`StartOverlayServer`), loopback/Origin szűrés, `RunBridgeAsync`, `HandleBridgeStdoutLine` (`_lastRoomId`-alapú `ResetSessionStats`).

### Overlay (Böngészőforrás)
- `Overlay/alert-overlay.html` / `.css` / `.js` — WebSocket kliens, `applyLayout` (`AlertCenterX` középpont-igazítással), `renderLeaderboard` (`rank-neutral` osztállyal), `showAlert` (`CustomLikeSoundUrl` támogatással), TTS lejátszási sor.
- `tiktok-bridge.js` — Node.js TikTok Live kliens, `fetchRoomInfoOnConnect: true` + `status_code` szűrés (`4003110` offline, `10002` induló/átmeneti -> `stream_starting` állapotüzenet), `3000` ms várakozási ciklus, 1,5 mp stabilitási ellenőrzés (`onEarlyEnd` / `STREAM_END` / `DISCONNECTED`), `isConfirmedOnline` flag (`markConfirmedOnline`), állapotváltozáshoz kötött (moderált) `[debug:room]` és `[debug:connect]` naplózás (`lastRoomDebugKey`, `lastConnectErr`), `roomId` átadás az `emitStatus`-ban, `handleGift` streak-puffer (a felesleges `https` import és a HTML-alapú `fetchHtml` / `resolveRoomIdFromWeb` előellenőrzés törölve).

### Audio & TTS
- `Audio/LocalSoundPlayer.cs` — Helyi MP3/audió lejátszás (`SemaphoreSlim` lockkal).
- `Tts/ITtsProvider.cs` & `EdgeNeuralTtsProvider.cs` — Neural TTS hangszintézis WebSocketen.

### UI (WPF)
- `UI/Models.cs` — `LiveState`, `LogCategory`, `AppSettings`, `BoxLayoutItem`, `DesignerLayoutData` (`AlertCenterX`, `CustomLikeSoundUrl`), `SourceLayerViewModel`.
- `UI/UiHelpers.cs` — Szín/font/gomb/asset segédfüggvények.
- `MainWindow.xaml` & `.cs` — Főablak, tálcaikon, logolás, `StartBridgeConnectionAsync` (feltételes `ReferenceEquals(_bridgeCts, myCts)` nullázás), `AlertVolumeChanged` -> `PushLayoutAndAssetsToEngine`, `ApplyTtsSettingsFromUi` (`ttsEnabled` bekötve), beállítások.
- `UI/MainWindow.Canvas.cs` — Vászon szerkesztő (drag/resize/rotate, portré/fekvő profil, `RefreshSourcesList`, tesztgombok `isTest: true`-val).
- `UI/MainWindow.Persistence.cs` — Beállítások és elrendezés mentése/betöltése (`SaveSettings`, `SaveLayout`, `AlertCenterX` számítás, `CustomLikeSoundUrl` mentés, `ApplyWindowsAutoStart`).
- `UI/OverlaysView.xaml` & `.cs` — Overlay galéria, fiók (drawer), hangerő/TTS csúszkák és `IsTtsEnabled` kapcsoló, MyInstants modal, élő előnézet (`gold` téma kivéve).
- `UI/CustomColorPickerDialog.cs`, `UI/CustomFilePickerDialog.cs`, `UI/UpdateCheckerDialog.cs` — Egyedi párbeszédablakok és GitHub auto-updater.
- `Styles/OverlayTheme.xaml` — Közös sötét UI stílusok.

## 3. Elvégzett javítások (v1.0.1)
1. TikTok élő-érzékelés (`tiktok-bridge.js`): `fetchRoomInfoOnConnect: true`, `status_code` szűrés (`4003110` offline várakozás, `10002` induló állapot -> `stream_starting` I18N üzenet), `3000` ms ciklusidő, 1,5 mp stabilitási ellenőrzés és `isConfirmedOnline` flag. Halott `https` import és HTML scraping kódok törölve.
2. Debug zajcsökkentés (`tiktok-bridge.js`): `lastRoomDebugKey`, `lastConnectErr` és `lastWaitingState` változók — a `[debug:room]`, `[debug:connect]` és várakozó státuszüzenetek csak állapotváltozáskor íródnak ki.
3. Csatlakozás gomb beragadása (`MainWindow.xaml.cs`): `ReferenceEquals(_bridgeCts, myCts)` feltételes nullázás a `finally` ágban.
4. Single-instance védelem (`Program.cs`): `Global\StreamOverlayController_SingleInstance_Mutex`.
5. Ranglista reset (`tiktok-bridge.js`, `LiveEngine.Server.cs`): `roomId` átadás és `_lastRoomId`-alapú `ResetSessionStats()`.
6. Teszt események (`LiveEngine.Events.cs`, `MainWindow.Canvas.cs`, `OverlaysView.xaml.cs`): `isTest` jelző, hogy a tesztgombok ne módosítsák a valódi statisztikát.
7. Alert pozíció és hangok (`Models.cs`, `MainWindow.Persistence.cs`, `alert-overlay.js`, `alert-overlay.css`): `AlertCenterX` tárolás/igazítás, `CustomLikeSoundUrl` használata a `like` ágban, `rank-neutral` egységesítés, `NormalizeAssetUrl` bekötése a `LiveEngine.cs`-ben.
8. TTS és hangerő (`OverlaysView.xaml.cs`, `MainWindow.xaml.cs`): `IsTtsEnabled` kapcsoló + `TtsVolumeSlider`, és `AlertVolumeChanged` -> `PushLayoutAndAssetsToEngine()`.
9. Nyelvi javítások (`AppLocalization.cs`): Német `status_missing_deps` (`"node_modules fehlen"`) és `canvas_test_follow` (`"👤 Follower"`) javítása.
10. Téma takarítás: `gold` téma kivezetése.