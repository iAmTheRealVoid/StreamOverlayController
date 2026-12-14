# \# Stream Overlay Controller

# 

# Modern, moduláris \*\*TikTok Live\*\* overlay vezérlő és \*\*Neural TTS\*\* (szövegfelolvasó) asztali alkalmazás Windowsra, beépített stúdió-vászon szerkesztővel és valós idejű WebSocket böngészőforrással (TikTok Live Studio / OBS Studio).

# 

# \## Letöltés és telepítés (Felhasználóknak)

# 

# Nincs szükség külön .NET vagy Node.js telepítésére — a telepítő minden szükséges összetevőt tartalmaz:

# 

# 1\. Nyisd meg a \*\*\[Releases (Kiadások)](../../releases/latest)\*\* oldalt.

# 2\. Töltsd le a \*\*`StreamOverlayController-Setup-v1.0.0.exe`\*\* telepítőt (vagy a hordozható `.zip` csomagot).

# 3\. Futtasd a telepítőt, majd indítsd el a \*\*Stream Overlay Controller\*\* alkalmazást.

# 

# > \*\*Megjegyzés:\*\* Mivel az alkalmazás még nem rendelkezik fizetős digitális aláírással, első indításkor a Windows SmartScreen figyelmeztetést jeleníthet meg. Kattints a \*\*További információk (More info)\*\*, majd a \*\*Futtatás mindenképp (Run anyway)\*\* gombra.

# 

# \---

# 

# \## EulerStream API kulcs igénylése és beállítása

# 

# A TikTok Live kapcsolat működéséhez egy ingyenes \*\*EulerStream\*\* (Sign API) kulcsra van szükség:

# 

# 1\. Nyisd meg az \[EulerStream](https://www.eulerstream.com/) weboldalt, és hozz létre egy ingyenes fiókot.

# 2\. Lépj be a \*\*Dashboard / API Keys\*\* menüpontba, és hozz létre egy új API kulcsot.

# 3\. Másold ki a generált kulcsot.

# 4\. A \*\*Stream Overlay Controller\*\* alkalmazásban lépj a bal oldali menüben a \*\*Beállítások\*\* fülre.

# 5\. Add meg a \*\*Csatornanév\*\* mezőben a TikTok felhasználónevedet, illeszd be a kulcsot az \*\*EulerStream API kulcs\*\* mezőbe, majd kattints a \*\*Mentés\*\* gombra (a program titkosítva tárolja a kulcsot a gépeden).

# 

# \---

# 

# \## Bekötés TikTok Live Studio / OBS Studio alá

# 

# 1\. A \*\*Beállítások\*\* fülön másold ki a \*\*Böngészőforrás URL\*\*-t (alapértelmezetten: `http://127.0.0.1.nip.io:8787/`).

# 2\. A streaming szoftverben adj hozzá egy új \*\*Böngésző (Browser Source)\*\* forrást.

# 3\. Illeszd be a másolt URL-t, és állítsd be a vászonnak megfelelő felbontást (`1080x1920` álló 9:16 nézethez, vagy `1920x1080` fekvő 16:9 nézethez).

# 4\. Egyedi modulokhoz használható URL paraméterek: `?module=coins`, `?module=likes`, `?module=alert`, `?module=frame`.

# 

# \---

# 

# \## Fejlesztőknek (Fordítás forráskódból)

# 

# \*\*Követelmények:\*\* Windows 10/11, .NET 10 SDK (Visual Studio 2026), Node.js 20+

# 

# 1\. Klónozd a repót:

# &#x20;  ```bash

# &#x20;  git clone \[https://github.com/](https://github.com/)<felhasznaloneved>/StreamOverlayController.git

# &#x20;  cd StreamOverlayController/StreamOverlayController

