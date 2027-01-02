window.OverlayHost.register("alert", {
  I18N: {
    hu: {
      locale: "hu-HU",
      viewer: "Néző",
      gift: "Ajándék",
      tplGift: "{username} {repeatcount} db {giftname} {gift} küldött!",
      tplFollow: "{username} mostantól a közösség tagja!",
      tplLike: "{username} elérte az {totallikecount} kedvelés mérföldkövet!"
    },
    en: {
      locale: "en-US",
      viewer: "Viewer",
      gift: "Gift",
      tplGift: "{username} sent {repeatcount}x {giftname} {gift}!",
      tplFollow: "{username} is now part of the community!",
      tplLike: "{username} reached the {totallikecount} likes milestone!"
    },
    de: {
      locale: "de-DE",
      viewer: "Zuschauer",
      gift: "Geschenk",
      tplGift: "{username} hat {repeatcount}x {giftname} {gift} gesendet!",
      tplFollow: "{username} ist jetzt Teil der Community!",
      tplLike: "{username} hat den Meilenstein von {totallikecount} Likes erreicht!"
    }
  },

  init(rootElement, ctx) {
    this.root = rootElement;
    this.ctx = ctx;
    this.card = rootElement.querySelector("#module-alert");
    this.alertMainImg = rootElement.querySelector("#alert-main-img");
    this.alertLottieBox = rootElement.querySelector("#alert-lottie-box");
    this.alertTextRow = rootElement.querySelector("#alert-text-row");

    this.currentLayout = null;
    this.currentLang = "hu";
    this.alertTimer = null;
    this.alertCleanupTimer = null;
    this.lottiePlayTimer = null;
    this.activeLottie = null;
    this._lottieRequestSeq = 0;
    this._giftBoxJsonText = null;
    this._giftBoxFetchPromise = null;

    this.ttsQueue = [];
    this.ttsPlaying = false;
    this.currentTtsAudio = null;

    this._onResize = () => {
      if (this.currentLayout) this.applyAlertLayout(this.currentLayout);
    };
    window.addEventListener("resize", this._onResize);
  },

  getLang() {
    return this.I18N[this.currentLang] || this.I18N.hu;
  },

  getCfg() {
    if (!this.currentLayout) return {};
    const isPortrait = !!this.currentLayout.IsPortrait;
    return this.currentLayout.ActiveAlert || (isPortrait ? this.currentLayout.PortraitAlert : this.currentLayout.LandscapeAlert) || {};
  },

  detectLanguageFromLayout(layout) {
    if (!layout) return this.currentLang;
    if (layout.Language && this.I18N[layout.Language.toLowerCase()]) {
      return layout.Language.toLowerCase();
    }
    const sample = `${layout.GiftAlertTemplate || ""} ${layout.ActiveCoins?.HeaderText || ""}`;
    if (/Top Gifters|sent \{repeatcount\}/i.test(sample)) return "en";
    if (/Top-Schenker|hat \{repeatcount\}/i.test(sample)) return "de";
    if (/Ajándékozók|küldött!/i.test(sample)) return "hu";
    return this.currentLang;
  },

  onEvent(msg) {
    if ((msg.type === "state" || msg.type === "layout_update") && msg.layout) {
      this.currentLayout = msg.layout;
      this.applyAlertLayout(msg.layout);
    } else if (msg.type === "alert") {
      this.showAlert(msg);
    } else if (msg.type === "tts") {
      this.enqueueTts(msg.audioUrl, msg.volume);
    } else if (msg.type === "tts_skip") {
      this.skipTts();
    }
  },

  applyAlertLayout(layout) {
    this.currentLang = this.detectLanguageFromLayout(layout);

    const isPortrait = !!layout.IsPortrait;
    const refW = isPortrait ? 360 : 640;
    const refH = isPortrait ? 640 : 360;
    const ratio = Math.min(window.innerWidth / refW, window.innerHeight / refH) || 1;

    const cfg = this.getCfg();
    const visible = typeof cfg.Visible === "boolean" ? cfg.Visible : false;
    this.root.style.display = visible ? "" : "none";

    const defLeft = isPortrait ? 53 : 180;
    const defTop = isPortrait ? 270 : 240;
    const defScale = isPortrait ? 0.82 : 0.90;

    const left = (typeof cfg.Left === "number" ? cfg.Left : defLeft) * ratio;
    const top = (typeof cfg.Top === "number" ? cfg.Top : defTop) * ratio;
    const scale = (typeof cfg.Scale === "number" && cfg.Scale > 0 ? cfg.Scale : defScale) * ratio;
    const rot = typeof cfg.Rotation === "number" ? cfg.Rotation : 0;
    const z = typeof cfg.ZIndex === "number" ? cfg.ZIndex : 10;
    const theme = (cfg.CardTheme || "transparent").toLowerCase();

    if (this.ctx.mode !== "preview") {
      const hasCenter = typeof layout.AlertCenterX === "number" && !Number.isNaN(layout.AlertCenterX);
      this.root.style.top = `${top}px`;
      if (hasCenter) {
        this.root.style.left = `${layout.AlertCenterX * ratio}px`;
        this.root.style.transformOrigin = "50% 0";
        this.root.style.transform = `translateX(-50%) scale(${scale}) rotate(${rot}deg)`;
      } else {
        this.root.style.left = `${left}px`;
        this.root.style.transformOrigin = "0 0";
        this.root.style.transform = `scale(${scale}) rotate(${rot}deg)`;
      }
    }

    this.root.style.zIndex = String(z);

    if (this.card) {
      if (cfg.FontFamily) {
        const safeFont = String(cfg.FontFamily).replace(/["'\\;<>]/g, "").trim();
        if (safeFont) this.card.style.fontFamily = `"${safeFont}", "Segoe UI", sans-serif`;
      }
      this.card.classList.remove("theme-transparent", "theme-glass", "theme-neon", "theme-dark");
      this.card.classList.add(`theme-${theme}`);
    }
  },

  releaseAudio(audio) {
    if (!audio) return;
    try {
      audio.onended = null;
      audio.onerror = null;
      audio.pause();
      audio.removeAttribute("src");
      audio.load();
    } catch {}
  },

  clearAlertMedia() {
    this._lottieRequestSeq++;
    if (this.lottiePlayTimer) {
      clearTimeout(this.lottiePlayTimer);
      this.lottiePlayTimer = null;
    }
    if (this.alertCleanupTimer) {
      clearTimeout(this.alertCleanupTimer);
      this.alertCleanupTimer = null;
    }
    if (this.activeLottie) {
      try { this.activeLottie.stop(); } catch {}
      try { this.activeLottie.destroy(); } catch {}
      this.activeLottie = null;
    }
    if (this.alertLottieBox) {
      this.alertLottieBox.innerHTML = "";
      this.alertLottieBox.style.display = "none";
    }
    if (this.alertMainImg) {
      this.alertMainImg.style.display = "none";
      this.alertMainImg.classList.remove("avatar-round");
      this.alertMainImg.removeAttribute("src");
    }
  },

  isSafeMediaUrl(url) {
    return typeof url === "string" && (/^\/(?!\/)/.test(url) || /^https:\/\//i.test(url));
  },

  showStaticAlertIcon(src, isRound = false) {
    if (!this.alertMainImg || !this.isSafeMediaUrl(src)) return;
    if (this.alertLottieBox) {
      this.alertLottieBox.innerHTML = "";
      this.alertLottieBox.style.display = "none";
    }
    this.alertMainImg.src = src;
    this.alertMainImg.classList.toggle("avatar-round", isRound);
    this.alertMainImg.style.display = "block";
  },

  loadGiftBoxAnimData() {
    if (this._giftBoxJsonText !== null) {
      return Promise.resolve(JSON.parse(this._giftBoxJsonText));
    }
    if (!this._giftBoxFetchPromise) {
      this._giftBoxFetchPromise = fetch("/gift-box.json", { cache: "no-cache" })
        .then(res => {
          if (!res.ok) throw new Error("HTTP " + res.status);
          return res.text();
        })
        .then(text => {
          this._giftBoxJsonText = text;
          return text;
        })
        .catch(err => {
          this._giftBoxFetchPromise = null;
          throw err;
        });
    }
    return this._giftBoxFetchPromise.then(text => JSON.parse(text));
  },

  showGiftBoxLottie() {
    if (typeof lottie === "undefined" || !this.alertLottieBox) {
      this.showStaticAlertIcon("/gift-box.png", false);
      return;
    }

    const reqSeq = ++this._lottieRequestSeq;
    this.alertLottieBox.style.display = "block";
    this.loadGiftBoxAnimData()
      .then(animData => {
        if (reqSeq !== this._lottieRequestSeq || !this.alertLottieBox || this.alertLottieBox.style.display === "none") {
          return;
        }
        if (this.activeLottie) {
          try { this.activeLottie.stop(); } catch {}
          try { this.activeLottie.destroy(); } catch {}
          this.activeLottie = null;
        }
        this.activeLottie = lottie.loadAnimation({
          container: this.alertLottieBox,
          renderer: "svg",
          loop: true,
          autoplay: false,
          animationData: animData
        });
        this.activeLottie.setSpeed(1.0);
        this.activeLottie.goToAndStop(0, true);
        if (this.lottiePlayTimer) clearTimeout(this.lottiePlayTimer);
        this.lottiePlayTimer = setTimeout(() => {
          this.lottiePlayTimer = null;
          if (reqSeq === this._lottieRequestSeq && this.activeLottie) {
            this.activeLottie.play();
          }
        }, 250);
      })
      .catch(() => {
        if (reqSeq === this._lottieRequestSeq) {
          this.showStaticAlertIcon("/gift-box.png", false);
        }
      });
  },

  playSound(url, volume = 0.85) {
    if (!this.isSafeMediaUrl(url)) return;
    try {
      const audio = new Audio(url);
      audio.volume = Math.max(0, Math.min(1, Number(volume)));
      let finished = false;
      const done = () => {
        if (finished) return;
        finished = true;
        clearTimeout(guard);
        this.releaseAudio(audio);
      };
      const guard = setTimeout(done, 30000);
      audio.onended = done;
      audio.onerror = done;
      audio.play().catch(done);
    } catch {}
  },

  showAlert(payload) {
    if (!this.card || !this.alertTextRow) return;

    const lang = this.getLang();
    const cfg = this.getCfg();
    const nameColor = cfg.ColorHex || "#38BDF8";
    const bodyColor = cfg.UserColorHex || "#F8FAFC";
    const valColor = cfg.ValueColorHex || "#F59E0B";

    const type = payload.alertType || "gift";
    const user = payload.user || lang.viewer;
    const vol = typeof this.currentLayout?.AlertVolume === "number" ? this.currentLayout.AlertVolume : 0.85;

    clearTimeout(this.alertTimer);
    clearTimeout(this.alertCleanupTimer);
    this.alertCleanupTimer = null;
    this.clearAlertMedia();
    this.alertTextRow.innerHTML = "";
    this.alertTextRow.style.color = bodyColor;

    if (type === "gift") {
      const soundUrl = payload.soundUrl || this.currentLayout?.CustomAlertSoundUrl || "";
      this.playSound(soundUrl, vol);
      this.showGiftBoxLottie();

      const tpl = this.currentLayout?.GiftAlertTemplate || lang.tplGift;
      const formatted = tpl
        .replace(/\{username\}/gi, "[[USER]]")
        .replace(/\{nickname\}/gi, "[[USER]]")
        .replace(/\{repeatcount\}/gi, `[[VAL:${payload.repeatCount || 1}]]`)
        .replace(/\{coins\}/gi, `[[VAL:${payload.coins || 1}]]`)
        .replace(/\{giftname\}/gi, `[[VAL:${payload.giftName || lang.gift}]]`)
        .replace(/\{gift\}/gi, "[[GIFTICON]]");

      this.renderStyledAlertTokens(formatted, user, nameColor, valColor, payload.giftImageUrl);
    } else if (type === "follow") {
      const soundUrl = payload.soundUrl || this.currentLayout?.CustomFollowSoundUrl || this.currentLayout?.CustomAlertSoundUrl || "";
      this.playSound(soundUrl, vol);

      const hasAvatar = !!payload.avatarUrl;
      this.showStaticAlertIcon(hasAvatar ? payload.avatarUrl : "/follow.png", hasAvatar);

      const tpl = this.currentLayout?.FollowAlertTemplate || lang.tplFollow;
      const formatted = tpl
        .replace(/\{username\}/gi, "[[USER]]")
        .replace(/\{nickname\}/gi, "[[USER]]")
        .replace(/\{gift\}/gi, "");

      this.renderStyledAlertTokens(formatted, user, nameColor, valColor, "");
    } else {
      const soundUrl = payload.soundUrl || this.currentLayout?.CustomLikeSoundUrl || this.currentLayout?.CustomAlertSoundUrl || "";
      this.playSound(soundUrl, vol);
      this.showStaticAlertIcon("/like.png", false);

      const tpl = this.currentLayout?.LikeAlertTemplate || lang.tplLike;
      const formatted = tpl
        .replace(/\{username\}/gi, "[[USER]]")
        .replace(/\{nickname\}/gi, "[[USER]]")
        .replace(/\{likecount\}/gi, `[[VAL:${Number(payload.likeCount || 100).toLocaleString(lang.locale)}]]`)
        .replace(/\{totallikecount\}/gi, `[[VAL:${Number(payload.totalLikes || 0).toLocaleString(lang.locale)}]]`)
        .replace(/\{gift\}/gi, "");

      this.renderStyledAlertTokens(formatted, user, nameColor, valColor, "");
    }

    this.card.classList.add("alert-visible");
    clearTimeout(this.alertTimer);
    this.alertTimer = setTimeout(() => {
      this.card.classList.remove("alert-visible");
      clearTimeout(this.alertCleanupTimer);
      this.alertCleanupTimer = setTimeout(() => {
        this.alertCleanupTimer = null;
        this.clearAlertMedia();
      }, 350);
    }, 4500);
  },

  renderStyledAlertTokens(text, user, nameColor, valColor, giftImgUrl) {
    const parts = text.split(/(\[\[USER\]\]|\[\[VAL:[^\]]+\]\]|\[\[GIFTICON\]\])/g);
    parts.forEach(part => {
      if (!part) return;
      if (part === "[[USER]]") {
        const s = document.createElement("span");
        s.style.color = nameColor;
        s.textContent = user;
        this.alertTextRow.appendChild(s);
      } else if (part.startsWith("[[VAL:")) {
        const s = document.createElement("span");
        s.style.color = valColor;
        s.textContent = part.slice(6, -2);
        this.alertTextRow.appendChild(s);
      } else if (part === "[[GIFTICON]]") {
        if (this.isSafeMediaUrl(giftImgUrl)) {
          const img = document.createElement("img");
          img.className = "alert-gift-inline";
          img.src = giftImgUrl;
          img.alt = "";
          this.alertTextRow.appendChild(img);
        }
      } else {
        this.alertTextRow.appendChild(document.createTextNode(part));
      }
    });
  },

  enqueueTts(audioUrl, volume = 0.9) {
    if (!audioUrl) return;
    this.ttsQueue.push({ audioUrl, volume });
    while (this.ttsQueue.length > 10) this.ttsQueue.shift();
    this.pumpTts();
  },

  pumpTts() {
    if (this.ttsPlaying) return;
    const item = this.ttsQueue.shift();
    if (!item) return;

    this.ttsPlaying = true;
    const audio = new Audio(item.audioUrl);
    audio.volume = Math.max(0, Math.min(1, Number(volumeOrDefault(item.volume))));
    this.currentTtsAudio = audio;

    let finished = false;
    const done = () => {
      if (finished) return;
      finished = true;
      clearTimeout(guard);
      this.releaseAudio(audio);
      if (this.currentTtsAudio === audio) this.currentTtsAudio = null;
      this.ttsPlaying = false;
      this.pumpTts();
    };
    const guard = setTimeout(done, 60000);

    audio.onended = done;
    audio.onerror = done;
    audio.play().catch(done);

    function volumeOrDefault(v) {
      return Number.isFinite(Number(v)) ? Number(v) : 0.9;
    }
  },

  skipTts() {
    this.ttsQueue.length = 0;
    const a = this.currentTtsAudio;
    if (a) {
      a.pause();
      a.dispatchEvent(new Event("ended"));
    }
  }
});