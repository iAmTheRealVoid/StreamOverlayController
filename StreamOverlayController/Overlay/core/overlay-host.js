(() => {
  const params = new URLSearchParams(window.location.search);
  const mode = (params.get("mode") || "live").toLowerCase(); // live | canvas | preview
  const onlyModule = params.get("module") || null;

  document.body.dataset.mode = mode;

  const stage = document.getElementById("overlay-stage");
  const registry = new Map(); // id -> plugin definíció
  const instances = new Map(); // id -> { manifest, root, plugin, settings }
  let lastState = null;

  // Globális regisztrációs felület a modulok script.js fájljaihoz
  window.OverlayHost = {
    mode,
    register(id, plugin) {
      if (!id || !plugin) return;
      registry.set(id, plugin);
    }
  };

  function getModuleSettings(manifest) {
    const settings = {};
    if (Array.isArray(manifest.settingsSchema)) {
      for (const field of manifest.settingsSchema) {
        if (field && field.key) settings[field.key] = field.default;
      }
    }
    return settings;
  }

  function applyLayout(instance, layout) {
    const root = instance.root;
    const def = instance.manifest.defaultLayout || {};
    const merged = { ...def, ...(layout || {}) };

    if (mode !== "preview") {
      if (typeof merged.x === "number") root.style.left = `${merged.x}px`;
      if (typeof merged.y === "number") root.style.top = `${merged.y}px`;
      if (typeof merged.width === "number") root.style.width = `${merged.width}px`;
      if (typeof merged.height === "number") root.style.height = `${merged.height}px`;
    }

    root.style.display = merged.visible === false ? "none" : "";

    if (typeof instance.plugin.onLayout === "function") {
      instance.plugin.onLayout(merged, instance.settings);
    }
  }

  function loadStylesheet(href) {
    return new Promise((resolve) => {
      const link = document.createElement("link");
      link.rel = "stylesheet";
      link.href = href;
      link.onload = () => resolve();
      link.onerror = () => resolve();
      document.head.appendChild(link);
    });
  }

  function loadScript(src) {
    return new Promise((resolve) => {
      const script = document.createElement("script");
      script.src = src;
      script.onload = () => resolve();
      script.onerror = () => resolve();
      document.body.appendChild(script);
    });
  }

  async function mountModule(manifest) {
    const id = manifest.id;
    if (!id) return;

    const base = `/modules/${encodeURIComponent(id)}`;
    const root = document.createElement("div");
    root.className = "module-root";
    root.dataset.module = id;
    stage.appendChild(root);

    // 1. HTML betöltése
    if (manifest.entryHtml) {
      try {
        const res = await fetch(`${base}/${manifest.entryHtml}`, { cache: "no-store" });
        if (res.ok) root.innerHTML = await res.text();
      } catch {}
    }

    // 2. CSS betöltése
    if (manifest.entryCss) {
      await loadStylesheet(`${base}/${manifest.entryCss}`);
    }

    // 3. JS betöltése
    if (manifest.entryJs) {
      await loadScript(`${base}/${manifest.entryJs}`);
    }

    const plugin = registry.get(id);
    if (!plugin) return;

    const settings = getModuleSettings(manifest);
    const instance = { manifest, root, plugin, settings };
    instances.set(id, instance);

    const ctx = {
      id,
      mode, // "live" | "canvas" | "preview" -> az alert modul itt dönt a Lottie vs PNG között
      baseUrl: base,
      getSetting(key, fallback) {
        return key in settings ? settings[key] : fallback;
      },
      log(...args) {
        console.log(`[Module:${id}]`, ...args);
      }
    };

    if (typeof plugin.init === "function") {
      plugin.init(root, ctx);
    }

    applyLayout(instance, lastState?.layout?.[id] || null);
  }

  function dispatchMessage(msg) {
    if (!msg || typeof msg !== "object") return;

    if (msg.type === "state") {
      lastState = msg;
      for (const [id, inst] of instances) {
        applyLayout(inst, msg.layout?.[id] || null);
      }
    }

    for (const inst of instances.values()) {
      if (typeof inst.plugin.onEvent === "function") {
        try {
          inst.plugin.onEvent(msg);
        } catch (err) {
          console.error(`[Module:${inst.manifest.id}] onEvent hiba:`, err);
        }
      }
    }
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
    const wsUrl = `${proto}//${window.location.host}/`;
    const ws = new WebSocket(wsUrl);
    activeWs = ws;

    ws.onmessage = (ev) => {
      try {
        dispatchMessage(JSON.parse(ev.data));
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

  async function boot() {
    try {
      const res = await fetch("/api/modules", { cache: "no-store" });
      if (!res.ok) return;

      const list = await res.json();
      const filtered = onlyModule
        ? list.filter((m) => m && m.id === onlyModule)
        : list;

      for (const manifest of filtered) {
        await mountModule(manifest);
      }
    } catch (err) {
      console.error("[OverlayHost] Nem sikerült betölteni a modulokat:", err);
    }

    connectWebSocket();

    if (typeof ResizeObserver === "function") {
      let lastW = window.innerWidth;
      let lastH = window.innerHeight;
      const ro = new ResizeObserver(() => {
        if (window.innerWidth !== lastW || window.innerHeight !== lastH) {
          lastW = window.innerWidth;
          lastH = window.innerHeight;
          window.dispatchEvent(new Event("resize"));
        }
      });
      ro.observe(document.documentElement);
    }
    setTimeout(() => window.dispatchEvent(new Event("resize")), 400);
    setTimeout(() => window.dispatchEvent(new Event("resize")), 1500);
  }

  boot();
})();