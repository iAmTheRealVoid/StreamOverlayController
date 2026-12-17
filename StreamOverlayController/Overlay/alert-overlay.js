(() => {
  const wsProto = location.protocol === "https:" ? "wss:" : "ws:";
  const wsUrl = `${wsProto}//${location.host}/`;
  const urlParams = new URLSearchParams(location.search);
  const onlyModule = (urlParams.get("module") || "").toLowerCase();

  const coinsMod = document.getElementById("module-coins");
  const likesMod = document.getElementById("module-likes");
  const alertMod = document.getElementById("module-alert");
  const frameMod = document.getElementById("module-frame");
  const frameImg = document.getElementById("custom-frame-img");

  const coinsHeader = document.getElementById("coins-header");
  const likesHeader = document.getElementById("likes-header");
  const coinsList = document.getElementById("coins-list");
  const likesList = document.getElementById("likes-list");

  const alertMainImg = document.getElementById("alert-main-img");
  const alertLottieBox = document.getElementById("alert-lottie-box");
  const alertTextRow = document.getElementById("alert-text-row");

  const I18N = {
    hu: {
      locale: "hu-HU",
      coinsHeader: "Ajándékozók",
      likesHeader: "Kedvelők",
      noData: "Még nincs adat",
      viewer: "Néző",
      gift: "Ajándék",
      tplGift: "{username} {repeatcount} db {giftname} {gift} küldött!",
      tplFollow: "{username} mostantól a közösség tagja!",
      tplLike: "{totallikecount} lájk mérföldkő elérve!"
    },
    en: {
      locale: "en-US",
      coinsHeader: "Top Gifters",
      likesHeader: "Top Likers",
      noData: "No data yet",
      viewer: "Viewer",
      gift: "Gift",
      tplGift: "{username} sent {repeatcount}x {giftname} {gift}!",
      tplFollow: "{username} is now part of the community!",
      tplLike: "{totallikecount} likes milestone reached!"
    },
    de: {
      locale: "de-DE",
      coinsHeader: "Top-Schenker",
      likesHeader: "Top-Liker",
      noData: "Noch keine Daten",
      viewer: "Zuschauer",
      gift: "Geschenk",
      tplGift: "{username} hat {repeatcount}x {giftname} {gift} gesendet!",
      tplFollow: "{username} ist jetzt Teil der Community!",
      tplLike: "{totallikecount} Likes-Meilenstein erreicht!"
    }
  };

  let currentLang = (urlParams.get("lang") || "hu").toLowerCase();
  let lastLeaderboards = { topCoins: [], topLikes: [] };
  let currentLayout = null;
  let alertTimer = null;
  let currentTtsAudio = null;
  let activeLottie = null;

  function detectLanguageFromLayout(layout) {
    if (!layout) return currentLang;
    if (layout.Language && I18N[layout.Language.toLowerCase()]) {
      return layout.Language.toLowerCase();
    }
    const sample = `${layout.GiftAlertTemplate || ""} ${layout.ActiveCoins?.HeaderText || ""}`;
    if (/Top Gifters|sent \{repeatcount\}/i.test(sample)) return "en";
    if (/Top-Schenker|hat \{repeatcount\}/i.test(sample)) return "de";
    if (/Ajándékozók|küldött!/i.test(sample)) return "hu";
    return currentLang;
  }

  function L() {
    return I18N[currentLang] || I18N.hu;
  }

  function applyModuleStyle(el, key, cfg, defLeft, defTop, defScale, defVis) {
  if (!el) return;
  if (onlyModule && onlyModule !== key) {
    el.classList.add("hidden-module");
    return;
  }

  const isPortrait = currentLayout ? !!currentLayout.IsPortrait : (window.innerHeight >= window.innerWidth);
  const refW = isPortrait ? 360 : 640;
  const refH = isPortrait ? 640 : 360;
  const ratio = Math.min(window.innerWidth / refW, window.innerHeight / refH) || 1;

  const item = cfg || {};
  const visible = typeof item.Visible === "boolean" ? item.Visible : defVis;
  el.classList.toggle("hidden-module", !visible);

  const left = (typeof item.Left === "number" ? item.Left : defLeft) * ratio;
  const top = (typeof item.Top === "number" ? item.Top : defTop) * ratio;
  const scale = (typeof item.Scale === "number" && item.Scale > 0 ? item.Scale : defScale) * ratio;
  const rot = typeof item.Rotation === "number" ? item.Rotation : 0;
  const z = typeof item.ZIndex === "number" ? item.ZIndex : 10;
  const theme = (item.CardTheme || "transparent").toLowerCase();

  if (key === "alert") {
    const hasCenter = currentLayout && typeof currentLayout.AlertCenterX === "number" && !Number.isNaN(currentLayout.AlertCenterX);
    el.style.top = `${top}px`;
    if (hasCenter) {
      el.style.left = `${currentLayout.AlertCenterX * ratio}px`;
      el.style.transformOrigin = "50% 0";
      el.style.transform = `translateX(-50%) scale(${scale}) rotate(${rot}deg)`;
    } else {
      el.style.left = `${left}px`;
      el.style.transformOrigin = "0 0";
      el.style.transform = `scale(${scale}) rotate(${rot}deg)`;
    }
  } else {
    el.style.left = `${left}px`;
    el.style.top = `${top}px`;
    el.style.transformOrigin = "0 0";
    el.style.transform = `scale(${scale}) rotate(${rot}deg)`;
  }

  el.style.zIndex = String(z);

  if (item.FontFamily) {
    el.style.fontFamily = `"${item.FontFamily}", "Segoe UI", sans-serif`;
  }

  el.classList.remove("theme-transparent", "theme-glass", "theme-neon", "theme-dark");
  el.classList.add(`theme-${theme}`);
}

  function applyLayout(layout) {
    if (!layout) return;
    currentLayout = layout;
    currentLang = detectLanguageFromLayout(layout);
    const lang = L();

    const isPortrait = !!layout.IsPortrait;
    const coins = layout.ActiveCoins || (isPortrait ? layout.PortraitCoins : layout.LandscapeCoins);
    const likes = layout.ActiveLikes || (isPortrait ? layout.PortraitLikes : layout.LandscapeLikes);
    const alert = layout.ActiveAlert || (isPortrait ? layout.PortraitAlert : layout.LandscapeAlert);
    const frame = layout.ActiveFrame || (isPortrait ? layout.PortraitFrame : layout.LandscapeFrame);

    applyModuleStyle(coinsMod, "coins", coins, isPortrait ? 14 : 24, isPortrait ? 16 : 18, isPortrait ? 0.85 : 0.90, false);
    applyModuleStyle(likesMod, "likes", likes, isPortrait ? 202 : 456, isPortrait ? 16 : 18, isPortrait ? 0.85 : 0.90, false);
    applyModuleStyle(alertMod, "alert", alert, isPortrait ? 53 : 180, isPortrait ? 270 : 240, isPortrait ? 0.82 : 0.90, false);
    applyModuleStyle(frameMod, "frame", frame, 0, 0, 1.0, false);

    if (coinsHeader) {
      coinsHeader.textContent = (coins && coins.HeaderText) ? coins.HeaderText : lang.coinsHeader;
      coinsHeader.style.color = (coins && coins.ColorHex) ? coins.ColorHex : "#F59E0B";
    }
    if (likesHeader) {
      likesHeader.textContent = (likes && likes.HeaderText) ? likes.HeaderText : lang.likesHeader;
      likesHeader.style.color = (likes && likes.ColorHex) ? likes.ColorHex : "#EF4444";
    }
    if (frameImg) {
      if (layout.CustomFrameUrl) frameImg.src = layout.CustomFrameUrl;
      else frameImg.removeAttribute("src");
    }

    renderLeaderboard(coinsList, lastLeaderboards.topCoins, "coins", true);
    renderLeaderboard(likesList, lastLeaderboards.topLikes, "likes", false);
  }

  function getActiveCfg(key) {
    if (!currentLayout) return {};
    const isPortrait = !!currentLayout.IsPortrait;
    if (key === "coins") return currentLayout.ActiveCoins || (isPortrait ? currentLayout.PortraitCoins : currentLayout.LandscapeCoins) || {};
    if (key === "likes") return currentLayout.ActiveLikes || (isPortrait ? currentLayout.PortraitLikes : currentLayout.LandscapeLikes) || {};
    return currentLayout.ActiveAlert || (isPortrait ? currentLayout.PortraitAlert : currentLayout.LandscapeAlert) || {};
  }

  function renderLeaderboard(container, rows, valueKey, isCoins) {
    if (!container) return;
    const lang = L();
    const cfg = getActiveCfg(isCoins ? "coins" : "likes");
    const userColor = cfg.UserColorHex || "#F8FAFC";
    const valColor = cfg.ValueColorHex || cfg.ColorHex || (isCoins ? "#F59E0B" : "#EF4444");
    const usePodium = cfg.UsePodiumColors !== false;

    const list = Array.isArray(rows) ? rows : [];
    container.innerHTML = "";

    if (list.length === 0) {
      const empty = document.createElement("div");
      empty.className = "lb-row";
      empty.style.opacity = "0.6";
      empty.textContent = lang.noData;
      container.appendChild(empty);
      return;
    }

    list.forEach((r, idx) => {
      const rank = idx + 1;
      const row = document.createElement("div");
      row.className = "lb-row";

      const leftGroup = document.createElement("span");
      leftGroup.className = "lb-user-group";

      const badge = document.createElement("span");
      const applyRankStyle = usePodium && rank <= 3;
      badge.className = `lb-rank-badge ${applyRankStyle ? `rank-${rank}` : "rank-neutral"}`;
      badge.textContent = String(rank);
      if (!applyRankStyle) {
        badge.style.background = "transparent";
        badge.style.border = "none";
        badge.style.boxShadow = "none";
        badge.style.color = userColor;
      }

      const userSpan = document.createElement("span");
      userSpan.className = "lb-user";
      userSpan.style.color = userColor;
      userSpan.textContent = r.user || lang.viewer;

      leftGroup.appendChild(badge);
      leftGroup.appendChild(userSpan);

      const scoreSpan = document.createElement("span");
      scoreSpan.className = "lb-score";
      scoreSpan.style.color = valColor;

      const num = Number(r[valueKey] || 0);
      const valText = document.createElement("span");
      valText.textContent = num.toLocaleString(lang.locale);
      scoreSpan.appendChild(valText);

      if (isCoins) {
        const coinImg = document.createElement("img");
        coinImg.className = "coin-icon";
        coinImg.src = "/coin.png";
        coinImg.alt = "";
        scoreSpan.appendChild(coinImg);
      } else {
        const heart = document.createElement("span");
        heart.className = "heart-icon";
        heart.textContent = "❤";
        scoreSpan.appendChild(heart);
      }

      row.appendChild(leftGroup);
      row.appendChild(scoreSpan);
      container.appendChild(row);
    });
  }

  function clearAlertMedia() {
    if (activeLottie) {
      try { activeLottie.destroy(); } catch {}
      activeLottie = null;
    }
    if (alertLottieBox) {
      alertLottieBox.innerHTML = "";
      alertLottieBox.style.display = "none";
    }
    if (alertMainImg) {
      alertMainImg.style.display = "none";
      alertMainImg.classList.remove("avatar-round");
    }
  }

  function showStaticAlertIcon(src, isRound = false) {
    if (!alertMainImg) return;
    if (alertLottieBox) {
      alertLottieBox.innerHTML = "";
      alertLottieBox.style.display = "none";
    }
    alertMainImg.src = src;
    alertMainImg.classList.toggle("avatar-round", isRound);
    alertMainImg.style.display = "block";
  }

  function showGiftBoxLottie() {
    if (typeof lottie === "undefined" || !alertLottieBox) {
      showStaticAlertIcon("/gift-box.png", false);
      return;
    }

    alertLottieBox.style.display = "block";
    fetch("/gift-box.json", { cache: "no-cache" })
      .then(res => {
        if (!res.ok) throw new Error("HTTP " + res.status);
        return res.json();
      })
      .then(animData => {
        if (!alertLottieBox || alertLottieBox.style.display === "none") return;
        activeLottie = lottie.loadAnimation({
          container: alertLottieBox,
          renderer: "svg",
          loop: true,
          autoplay: false,
          animationData: animData
        });
        activeLottie.setSpeed(1.0);
        activeLottie.goToAndStop(0, true);
        setTimeout(() => {
          if (activeLottie) activeLottie.play();
        }, 250);
      })
      .catch(() => {
        showStaticAlertIcon("/gift-box.png", false);
      });
  }

  function playSound(url, volume = 0.85) {
    if (!url) return;
    try {
      const audio = new Audio(url);
      audio.volume = Math.max(0, Math.min(1, Number(volume)));
      audio.play().catch(() => {});
    } catch {}
  }

  function showAlert(payload) {
    if (!alertMod || !alertTextRow) return;
    if (onlyModule && onlyModule !== "alert") return;

    const lang = L();
    const cfg = getActiveCfg("alert");
    const nameColor = cfg.ColorHex || "#38BDF8";
    const bodyColor = cfg.UserColorHex || "#F8FAFC";
    const valColor = cfg.ValueColorHex || "#F59E0B";

    const type = payload.alertType || "gift";
    const user = payload.user || lang.viewer;
    const vol = typeof currentLayout?.AlertVolume === "number" ? currentLayout.AlertVolume : 0.85;

    clearAlertMedia();
    alertTextRow.innerHTML = "";
    alertTextRow.style.color = bodyColor;

    if (type === "gift") {
      const soundUrl = payload.soundUrl || currentLayout?.CustomAlertSoundUrl || "";
      playSound(soundUrl, vol);
      showGiftBoxLottie();

      const tpl = currentLayout?.GiftAlertTemplate || lang.tplGift;
      const formatted = tpl
        .replace(/\{username\}/gi, `[[USER]]`)
        .replace(/\{nickname\}/gi, `[[USER]]`)
        .replace(/\{repeatcount\}/gi, `[[VAL:${payload.repeatCount || 1}]]`)
        .replace(/\{coins\}/gi, `[[VAL:${payload.coins || 1}]]`)
        .replace(/\{giftname\}/gi, `[[VAL:${payload.giftName || lang.gift}]]`)
        .replace(/\{gift\}/gi, `[[GIFTICON]]`);

      renderStyledAlertTokens(formatted, user, nameColor, valColor, payload.giftImageUrl);
    } else if (type === "follow") {
      const soundUrl = payload.soundUrl || currentLayout?.CustomFollowSoundUrl || currentLayout?.CustomAlertSoundUrl || "";
      playSound(soundUrl, vol);

      const hasAvatar = !!payload.avatarUrl;
      showStaticAlertIcon(hasAvatar ? payload.avatarUrl : "/follow.png", hasAvatar);

      const tpl = currentLayout?.FollowAlertTemplate || lang.tplFollow;
      const formatted = tpl
        .replace(/\{username\}/gi, `[[USER]]`)
        .replace(/\{nickname\}/gi, `[[USER]]`)
        .replace(/\{gift\}/gi, "");
      renderStyledAlertTokens(formatted, user, nameColor, valColor, "");
    } else {
      const soundUrl = payload.soundUrl || currentLayout?.CustomLikeSoundUrl || currentLayout?.CustomAlertSoundUrl || "";
      playSound(soundUrl, vol);
      showStaticAlertIcon("/like.png", false);

      const tpl = currentLayout?.LikeAlertTemplate || lang.tplLike;
      const formatted = tpl
        .replace(/\{username\}/gi, `[[USER]]`)
        .replace(/\{nickname\}/gi, `[[USER]]`)
        .replace(/\{likecount\}/gi, `[[VAL:${Number(payload.likeCount || 100).toLocaleString(lang.locale)}]]`)
        .replace(/\{totallikecount\}/gi, `[[VAL:${Number(payload.totalLikes || 0).toLocaleString(lang.locale)}]]`)
        .replace(/\{gift\}/gi, "");
      renderStyledAlertTokens(formatted, user, nameColor, valColor, "");
    }

    alertMod.classList.add("alert-visible");
    clearTimeout(alertTimer);
    alertTimer = setTimeout(() => {
      alertMod.classList.remove("alert-visible");
    }, 4500);
  }

  function renderStyledAlertTokens(text, user, nameColor, valColor, giftImgUrl) {
    const parts = text.split(/(\[\[USER\]\]|\[\[VAL:[^\]]+\]\]|\[\[GIFTICON\]\])/g);
    parts.forEach(part => {
      if (!part) return;
      if (part === "[[USER]]") {
        const s = document.createElement("span");
        s.style.color = nameColor;
        s.textContent = user;
        alertTextRow.appendChild(s);
      } else if (part.startsWith("[[VAL:")) {
        const s = document.createElement("span");
        s.style.color = valColor;
        s.textContent = part.slice(6, -2);
        alertTextRow.appendChild(s);
      } else if (part === "[[GIFTICON]]") {
        if (giftImgUrl) {
          const img = document.createElement("img");
          img.className = "alert-gift-inline";
          img.src = giftImgUrl;
          img.alt = "";
          alertTextRow.appendChild(img);
        }
      } else {
        alertTextRow.appendChild(document.createTextNode(part));
      }
    });
  }

  const ttsQueue = [];
  let ttsPlaying = false;

  function enqueueTts(audioUrl, volume = 0.9) {
    if (!audioUrl) return;
    ttsQueue.push({ audioUrl, volume });
    while (ttsQueue.length > 10) ttsQueue.shift();
    pumpTts();
  }

  function pumpTts() {
    if (ttsPlaying) return;
    const item = ttsQueue.shift();
    if (!item) return;

    ttsPlaying = true;
    const audio = new Audio(item.audioUrl);
    audio.volume = Math.max(0, Math.min(1, Number(item.volume)));
    currentTtsAudio = audio;

    let finished = false;
    const guard = setTimeout(() => done(), 60000);
    const done = () => {
      if (finished) return;
      finished = true;
      clearTimeout(guard);
      if (currentTtsAudio === audio) currentTtsAudio = null;
      ttsPlaying = false;
      pumpTts();
    };

    audio.onended = done;
    audio.onerror = done;
    audio.play().catch(done);
  }

  function skipTts() {
    ttsQueue.length = 0;
    const a = currentTtsAudio;
    if (a) {
      a.pause();
      a.dispatchEvent(new Event("ended"));
    }
  }

  function connect() {
    const ws = new WebSocket(wsUrl);
    ws.onmessage = (ev) => {
      let msg;
      try { msg = JSON.parse(ev.data); } catch { return; }
      if (!msg || !msg.type) return;

      if (msg.type === "state" || msg.type === "layout_update") {
        if (msg.layout) applyLayout(msg.layout);
      } else if (msg.type === "leaderboards") {
        lastLeaderboards = { topCoins: msg.topCoins || [], topLikes: msg.topLikes || [] };
        renderLeaderboard(coinsList, lastLeaderboards.topCoins, "coins", true);
        renderLeaderboard(likesList, lastLeaderboards.topLikes, "likes", false);
      } else if (msg.type === "alert") {
        showAlert(msg);
      } else if (msg.type === "tts") {
        enqueueTts(msg.audioUrl, msg.volume);
      } else if (msg.type === "tts_skip") {
        skipTts();
      }
    };
    ws.onclose = () => setTimeout(connect, 2500);
    ws.onerror = () => { try { ws.close(); } catch {} };
  }

  window.addEventListener("resize", () => { if (currentLayout) applyLayout(currentLayout); });
  connect();
})();