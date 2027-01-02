(() => {
  const params = new URLSearchParams(window.location.search);
  const rawTheme = (params.get("theme") || "glass").toLowerCase();
  const allowedThemes = new Set(["glass", "dark", "neon", "transparent"]);
  const theme = allowedThemes.has(rawTheme) ? rawTheme : "glass";
  const showKeys = params.get("keys") === "1";
  const customTitle = (params.get("title") || "").trim();

  const card = document.getElementById("guide-card");
  const titleEl = document.getElementById("guide-title");
  const statusDot = document.getElementById("status-dot");
  const stateEl = document.getElementById("guide-state");
  const listEl = document.getElementById("guide-list");

  card.classList.remove("theme-glass", "theme-dark", "theme-neon", "theme-transparent");
  card.classList.add(`theme-${theme}`);
  if (customTitle) titleEl.textContent = customTitle;

  const rowMap = new Map();
  const flashTimers = new Map();

  function formatActionLabel(name) {
    const raw = String(name || "").trim();
    if (!raw) return "Művelet";
    const dashIdx = raw.indexOf(" – ");
    if (dashIdx >= 0 && dashIdx + 3 < raw.length) return raw.slice(dashIdx + 3).trim();
    const asciiIdx = raw.indexOf(" - ");
    if (asciiIdx >= 0 && asciiIdx + 3 < raw.length) return raw.slice(asciiIdx + 3).trim();
    return raw;
  }

  function createBadge(rule) {
    const badge = document.createElement("span");
    badge.className = "guide-badge";

    if (rule.triggerType === "gift") {
      badge.classList.add("badge-gift");
      const text = document.createElement("span");
      text.textContent = rule.maxCoins > 0 ? `${rule.minCoins}–${rule.maxCoins}` : `${rule.minCoins}+`;
      const coin = document.createElement("img");
      coin.className = "badge-coin";
      coin.src = "/coin.png";
      coin.alt = "";
      badge.appendChild(text);
      badge.appendChild(coin);
      return badge;
    }

    if (rule.triggerType === "like_milestone") {
      badge.classList.add("badge-like");
      badge.textContent = `❤ ${Number(rule.likeStep || 500).toLocaleString("hu-HU")}`;
      return badge;
    }

    badge.classList.add("badge-follow");
    badge.textContent = "+ KÖVETÉS";
    return badge;
  }

  function renderGuide(data) {
    if (!data) return;

    const enabled = !!data.enabled;
    card.classList.toggle("is-paused", !enabled);
    statusDot.classList.toggle("is-online", enabled);
    stateEl.classList.toggle("is-online", enabled);
    stateEl.textContent = enabled ? "AKTÍV" : "SZÜNET";

    const rules = Array.isArray(data.rules) ? data.rules : [];
    listEl.innerHTML = "";
    rowMap.clear();

    if (!rules.length) {
      const empty = document.createElement("div");
      empty.className = "guide-empty";
      empty.textContent = "Nincs bekapcsolt szabály";
      listEl.appendChild(empty);
      return;
    }

    for (const rule of rules) {
      const row = document.createElement("div");
      row.className = "guide-row";

      row.appendChild(createBadge(rule));

      const textCol = document.createElement("div");
      textCol.className = "guide-text-col";

      const actionEl = document.createElement("span");
      actionEl.className = "guide-action";
      actionEl.textContent = formatActionLabel(rule.name);
      textCol.appendChild(actionEl);

      if (showKeys && rule.summary) {
        const keysEl = document.createElement("span");
        keysEl.className = "guide-keys";
        keysEl.textContent = rule.summary;
        textCol.appendChild(keysEl);
      }

      row.appendChild(textCol);
      listEl.appendChild(row);
      if (rule.id) rowMap.set(rule.id, row);
    }
  }

  function flashRule(ruleId) {
    const row = rowMap.get(ruleId);
    if (!row) return;
    row.classList.add("is-triggered");
    const prev = flashTimers.get(ruleId);
    if (prev) clearTimeout(prev);
    const t = setTimeout(() => {
      row.classList.remove("is-triggered");
      flashTimers.delete(ruleId);
    }, 1100);
    flashTimers.set(ruleId, t);
  }

  async function loadInitial() {
    try {
      const res = await fetch("/api/game-guide", { cache: "no-store" });
      if (res.ok) renderGuide(await res.json());
    } catch {}
  }

  let activeWs = null;
  let reconnectTimer = null;

  function connectWebSocket() {
    if (reconnectTimer) {
      clearTimeout(reconnectTimer);
      reconnectTimer = null;
    }
    if (activeWs && (activeWs.readyState === WebSocket.OPEN || activeWs.readyState === WebSocket.CONNECTING)) {
      return;
    }

    const proto = window.location.protocol === "https:" ? "wss:" : "ws:";
    const ws = new WebSocket(`${proto}//${window.location.host}/`);
    activeWs = ws;

    ws.onmessage = (ev) => {
      try {
        const msg = JSON.parse(ev.data);
        if (msg?.type === "game_guide") {
          renderGuide(msg);
        } else if (msg?.type === "game_guide_trigger" && msg.ruleId) {
          flashRule(msg.ruleId);
        }
      } catch {}
    };

    ws.onerror = () => {
      try { ws.close(); } catch {}
    };

    ws.onclose = () => {
      if (activeWs !== ws) return;
      activeWs = null;
      if (!reconnectTimer) {
        reconnectTimer = setTimeout(() => {
          reconnectTimer = null;
          connectWebSocket();
        }, 1500);
      }
    };
  }

  loadInitial();
  connectWebSocket();
})();

