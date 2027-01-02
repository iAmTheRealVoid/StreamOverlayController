window.OverlayHost.register("frame", {
  init(rootElement, ctx) {
    this.root = rootElement;
    this.ctx = ctx;
    this.img = rootElement.querySelector("#custom-frame-img");
    this.lastLayout = null;
    this._lastFrameUrl = null;

    this._onResize = () => {
      if (this.lastLayout) this.applyFrameLayout(this.lastLayout);
    };
    window.addEventListener("resize", this._onResize);
  },

  onEvent(msg) {
    if ((msg.type === "state" || msg.type === "layout_update") && msg.layout) {
      this.lastLayout = msg.layout;
      this.applyFrameLayout(msg.layout);
    }
  },

  onLayout(layout) {
    if (!layout) return;
    if (layout.IsPortrait !== undefined || layout.ActiveFrame !== undefined) {
      this.lastLayout = layout;
      this.applyFrameLayout(layout);
    }
  },

  applyFrameLayout(layout) {
    const isPortrait = !!layout.IsPortrait;
    const refW = isPortrait ? 360 : 640;
    const refH = isPortrait ? 640 : 360;
    const ratio = Math.min(window.innerWidth / refW, window.innerHeight / refH) || 1;

    const cfg = layout.ActiveFrame || (isPortrait ? layout.PortraitFrame : layout.LandscapeFrame) || {};
    const visible = typeof cfg.Visible === "boolean" ? cfg.Visible : false;

    this.root.style.display = visible ? "" : "none";

    const left = (typeof cfg.Left === "number" ? cfg.Left : 0) * ratio;
    const top = (typeof cfg.Top === "number" ? cfg.Top : 0) * ratio;
    const scale = (typeof cfg.Scale === "number" && cfg.Scale > 0 ? cfg.Scale : 1.0) * ratio;
    const rot = typeof cfg.Rotation === "number" ? cfg.Rotation : 0;
    const z = typeof cfg.ZIndex === "number" ? cfg.ZIndex : 10;

    if (this.ctx.mode !== "preview") {
      this.root.style.left = `${left}px`;
      this.root.style.top = `${top}px`;
      this.root.style.transformOrigin = "0 0";
      this.root.style.transform = `scale(${scale}) rotate(${rot}deg)`;
    }

    this.root.style.zIndex = String(z);

    if (this.img) {
      const nextUrl = layout.CustomFrameUrl || "";
      if (nextUrl !== this._lastFrameUrl) {
        this._lastFrameUrl = nextUrl;
        const isSafe = /^\/(?!\/)/.test(nextUrl) || /^https:\/\//i.test(nextUrl);
        if (nextUrl && isSafe) {
          this.img.src = nextUrl;
        } else {
          this.img.removeAttribute("src");
        }
      }
    }
  }
});