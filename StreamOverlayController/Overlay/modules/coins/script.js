window.OverlayHost.register("coins", {
  I18N: {
    hu: { locale: "hu-HU", header: "Ajándékozók", noData: "Még nincs adat", viewer: "Néző" },
    en: { locale: "en-US", header: "Top Gifters", noData: "No data yet", viewer: "Viewer" },
    de: { locale: "de-DE", header: "Top-Schenker", noData: "Noch keine Daten", viewer: "Zuschauer" }
  },

  init(rootElement, ctx) {
    this.root = rootElement;
    this.ctx = ctx;
    this.card = rootElement.querySelector("#module-coins");
    this.header = rootElement.querySelector("#coins-header");
    this.list = rootElement.querySelector("#coins-list");
    this.currentLayout = null;
    this.lastRows = [];
    this.currentLang = "hu";
    this._rowPool = [];
    this._emptyEl = null;

    this._onResize = () => {
      if (this.currentLayout) this.applyCoinsLayout(this.currentLayout);
    };
    window.addEventListener("resize", this._onResize);
  },

  getLang() {
    return this.I18N[this.currentLang] || this.I18N.hu;
  },

  getCfg() {
    if (!this.currentLayout) return {};
    const isPortrait = !!this.currentLayout.IsPortrait;
    return this.currentLayout.ActiveCoins || (isPortrait ? this.currentLayout.PortraitCoins : this.currentLayout.LandscapeCoins) || {};
  },

  onEvent(msg) {
    if ((msg.type === "state" || msg.type === "layout_update") && msg.layout) {
      this.currentLayout = msg.layout;
      this.applyCoinsLayout(msg.layout);
    } else if (msg.type === "leaderboards") {
      this.lastRows = Array.isArray(msg.topCoins) ? msg.topCoins : [];
      this.render();
    }
  },

  applyCoinsLayout(layout) {
    if (layout.Language && this.I18N[layout.Language.toLowerCase()]) {
      this.currentLang = layout.Language.toLowerCase();
    }

    const isPortrait = !!layout.IsPortrait;
    const refW = isPortrait ? 360 : 640;
    const refH = isPortrait ? 640 : 360;
    const ratio = Math.min(window.innerWidth / refW, window.innerHeight / refH) || 1;

    const cfg = this.getCfg();
    const visible = typeof cfg.Visible === "boolean" ? cfg.Visible : false;
    this.root.style.display = visible ? "" : "none";

    const defLeft = isPortrait ? 14 : 24;
    const defTop = isPortrait ? 16 : 18;
    const defScale = isPortrait ? 0.85 : 0.90;

    const left = (typeof cfg.Left === "number" ? cfg.Left : defLeft) * ratio;
    const top = (typeof cfg.Top === "number" ? cfg.Top : defTop) * ratio;
    const scale = (typeof cfg.Scale === "number" && cfg.Scale > 0 ? cfg.Scale : defScale) * ratio;
    const rot = typeof cfg.Rotation === "number" ? cfg.Rotation : 0;
    const z = typeof cfg.ZIndex === "number" ? cfg.ZIndex : 10;
    const theme = (cfg.CardTheme || "transparent").toLowerCase();

    if (this.ctx.mode !== "preview") {
      this.root.style.left = `${left}px`;
      this.root.style.top = `${top}px`;
      this.root.style.transformOrigin = "0 0";
      this.root.style.transform = `scale(${scale}) rotate(${rot}deg)`;
    }

    this.root.style.zIndex = String(z);

    if (this.card) {
      if (cfg.FontFamily) {
        this.card.style.fontFamily = `"${cfg.FontFamily}", "Segoe UI", sans-serif`;
      }
      this.card.classList.remove("theme-transparent", "theme-glass", "theme-neon", "theme-dark");
      this.card.classList.add(`theme-${theme}`);
    }

    const lang = this.getLang();
    if (this.header) {
      this.header.textContent = cfg.HeaderText || lang.header;
      this.header.style.color = cfg.ColorHex || "#F59E0B";
    }

    this.render();
  },

  ensurePool() {
    if (this._rowPool.length > 0 || !this.list) return;
    this.list.innerHTML = "";

    const empty = document.createElement("div");
    empty.className = "lb-row";
    empty.style.opacity = "0.6";
    empty.style.display = "none";
    this.list.appendChild(empty);
    this._emptyEl = empty;

    for (let i = 0; i < 5; i++) {
      const row = document.createElement("div");
      row.className = "lb-row";
      row.style.display = "none";

      const leftGroup = document.createElement("span");
      leftGroup.className = "lb-user-group";

      const badge = document.createElement("span");
      badge.textContent = String(i + 1);

      const userSpan = document.createElement("span");
      userSpan.className = "lb-user";

      leftGroup.appendChild(badge);
      leftGroup.appendChild(userSpan);

      const scoreSpan = document.createElement("span");
      scoreSpan.className = "lb-score";

      const valText = document.createElement("span");
      scoreSpan.appendChild(valText);

      const coinImg = document.createElement("img");
      coinImg.className = "coin-icon";
      coinImg.src = "/coin.png";
      coinImg.alt = "";
      scoreSpan.appendChild(coinImg);

      row.appendChild(leftGroup);
      row.appendChild(scoreSpan);
      this.list.appendChild(row);
      this._rowPool.push({ row, badge, userSpan, scoreSpan, valText });
    }
  },

  render() {
    if (!this.list) return;
    this.ensurePool();

    const lang = this.getLang();
    const cfg = this.getCfg();
    const userColor = cfg.UserColorHex || "#F8FAFC";
    const valColor = cfg.ValueColorHex || cfg.ColorHex || "#F59E0B";
    const usePodium = cfg.UsePodiumColors !== false;

    const count = Math.min(this.lastRows.length, 5);
    if (this._emptyEl) {
      this._emptyEl.style.display = count === 0 ? "" : "none";
      if (count === 0) this._emptyEl.textContent = lang.noData;
    }

    for (let idx = 0; idx < 5; idx++) {
      const slot = this._rowPool[idx];
      if (idx >= count) {
        slot.row.style.display = "none";
        continue;
      }

      const r = this.lastRows[idx];
      const rank = idx + 1;
      slot.row.style.display = "";

      const applyRankStyle = usePodium && rank <= 3;
      const badgeClass = `lb-rank-badge ${applyRankStyle ? `rank-${rank}` : "rank-neutral"}`;
      if (slot.badge.className !== badgeClass) slot.badge.className = badgeClass;
      if (!applyRankStyle) {
        slot.badge.style.background = "transparent";
        slot.badge.style.border = "none";
        slot.badge.style.boxShadow = "none";
        slot.badge.style.color = userColor;
      } else {
        slot.badge.style.background = "";
        slot.badge.style.border = "";
        slot.badge.style.boxShadow = "";
        slot.badge.style.color = "";
      }

      slot.userSpan.style.color = userColor;
      const userName = r.user || lang.viewer;
      if (slot.userSpan.textContent !== userName) slot.userSpan.textContent = userName;

      slot.scoreSpan.style.color = valColor;
      const formatted = Number(r.coins || 0).toLocaleString(lang.locale);
      if (slot.valText.textContent !== formatted) slot.valText.textContent = formatted;
    }
  }
});