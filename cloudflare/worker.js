const REPO = "Cruzjoseandres/Web-Agent-Manager";
const API_URL = "https://api.github.com/repos/" + REPO + "/releases/latest";
const FALLBACK = {
  version: "v1.0.2",
  fullUrl: "https://github.com/" + REPO + "/releases/download/v1.0.2/WebAgentManager-Full-Setup.exe",
  fullSize: 99146689,
  fullSha256: "bf2fa62e4bb6d5fe4cb669f89d83bbc7b3761f7e930e939058cd7779076234d5",
  setupUrl: "https://github.com/" + REPO + "/releases/download/v1.0.2/WebAgentManager-Setup.exe",
  setupSha256: "8295244ff78299feabe7a52ea75ad27b864cf61f2540a7febb04a4023a4a65db",
  setupSize: 2760809
};

function getSha256(asset, fallback) {
  const digest = asset?.digest;
  return typeof digest === "string" && /^sha256:[0-9a-fA-F]{64}$/.test(digest)
    ? digest.slice("sha256:".length)
    : fallback;
}

const PRIVATE_REFERENCE = /github(?:\.com)?|cruzjoseandres/i;

const BRAND_ICON = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">
  <path fill="#FFF" stroke="#000" stroke-opacity=".08"
    d="M28 .5H72C90 .5 99.5 10 99.5 28V72C99.5 90 90 99.5 72 99.5H28C10 99.5 .5 90 .5 72V28C.5 10 10 .5 28 .5Z"/>
  <g fill="none" stroke="#007B7A">
    <ellipse cx="50" cy="49" rx="34" ry="34.6" stroke-width="5"/>
    <path stroke-width="2.6"
      d="M50 14.4C41 14.4 32.5 32 32.5 49S41 83.6 50 83.6 67.5 66 67.5 49 59 14.4 50 14.4ZM50 14.4V83.6M20 31.7H80M16 48.5H84M20 66.6H80"/>
  </g>
  <defs>
    <g id="rear-user">
      <path d="M32.6 59.3C32.6 52.7 37.3 46.7 42.2 46.7S51.8 52.7 51.8 59.3Z"/>
      <circle cx="42.2" cy="41.8" r="5.2"/>
    </g>
    <g id="front-user">
      <path d="M39.9 66.6C39.9 60 45.7 54.5 52.4 54.5S64.6 60 64.6 66.6Q64.6 69.1 61.8 69.1H42.7Q39.9 69.1 39.9 66.6Z"/>
      <circle cx="52.8" cy="48.5" r="6.5"/>
    </g>
  </defs>
  <use href="#rear-user" fill="#FFF" stroke="#FFF" stroke-width="2.3" stroke-linejoin="round"/>
  <use href="#rear-user" fill="#4A4A4A"/>
  <use href="#front-user" fill="#FFF" stroke="#FFF" stroke-width="2.3" stroke-linejoin="round"/>
  <use href="#front-user" fill="#4A4A4A"/>
</svg>`;

function sanitizeReleaseNotes(notes) {
  if (typeof notes !== "string") return "";
  return notes.split("\n").filter(line => !PRIVATE_REFERENCE.test(line)).join("\n");
}

async function getLatestReleaseInfo() {
  try {
    const res = await fetch(API_URL, {
      headers: {
        "User-Agent": "WebAgentManager-Landing/1.0",
        "Accept": "application/vnd.github+json"
      },
      cf: { cacheTtl: 300, cacheEverything: true }
    });
    if (!res.ok) return FALLBACK;
    const data = await res.json();
    const assets = Array.isArray(data.assets) ? data.assets : [];
    const full = assets.find(a => a && typeof a.name === "string" && a.name.toLowerCase() === "webagentmanager-full-setup.exe");
    const setup = assets.find(a => a && typeof a.name === "string" && a.name.toLowerCase() === "webagentmanager-setup.exe");
    return {
      version: typeof data.tag_name === "string" && data.tag_name && !PRIVATE_REFERENCE.test(data.tag_name)
        ? data.tag_name
        : FALLBACK.version,
      fullUrl: (full && full.browser_download_url) || FALLBACK.fullUrl,
      fullSize: (full && full.size) || FALLBACK.fullSize,
      fullSha256: getSha256(full, FALLBACK.fullSha256),
      setupSha256: getSha256(setup, FALLBACK.setupSha256),
      setupUrl: (setup && setup.browser_download_url) || FALLBACK.setupUrl,
      setupSize: (setup && setup.size) || FALLBACK.setupSize,
      notes: sanitizeReleaseNotes(data.body)
    };
  } catch {
    return FALLBACK;
  }
}

function formatMb(bytes) {
  return (bytes / (1024 * 1024)).toFixed(1) + " MB";
}

function escapeHtml(str) {
  return String(str).replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}

function renderHtml(info) {
  const version = escapeHtml(info.version);
  const fullMb = formatMb(info.fullSize);
  const setupMb = formatMb(info.setupSize);
  return `<!doctype html>
<html lang="es">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <link rel="icon" type="image/svg+xml" href="/favicon.svg" />
  <title>TOTVS WebAgent Manager — Descarga oficial</title>
  <meta name="description" content="Gestor moderno de clientes, ambientes y versiones para TOTVS WebAgent en Windows." />
  <script>
    (function() {
      try {
        var saved = localStorage.getItem("wam-theme");
        var dark = saved ? saved === "dark" : window.matchMedia("(prefers-color-scheme: dark)").matches;
        document.documentElement.setAttribute("data-theme", dark ? "dark" : "light");
      } catch (e) {}
    })();
  </script>
  <style>
    :root {
      --bg: #F5F5F7;
      --surface: #FFFFFF;
      --surface-soft: #F2F2F7;
      --surface-hover: #E8E8ED;
      --text: #1D1D1F;
      --text-secondary: #6E6E73;
      --border: rgba(0, 0, 0, 0.08);
      --blue: #007AFF;
      --blue-hover: #0066D6;
      --blue-tint: rgba(0, 122, 255, 0.09);
      --green: #1E8E3E;
      --green-bg: rgba(52, 199, 89, 0.12);
      --shadow: 0 10px 30px rgba(0, 0, 0, 0.06), 0 1px 2px rgba(0, 0, 0, 0.04);
      --card-shadow: 0 4px 16px rgba(0, 0, 0, 0.03);
      --radius-lg: 20px;
      --radius-md: 14px;
    }
    html[data-theme="dark"] {
      --bg: #1C1C1E;
      --surface: #2C2C2E;
      --surface-soft: #3A3A3C;
      --surface-hover: #48484A;
      --text: #F5F5F7;
      --text-secondary: #AEAEB2;
      --border: rgba(255, 255, 255, 0.10);
      --blue: #0A84FF;
      --blue-hover: #409CFF;
      --blue-tint: rgba(10, 132, 255, 0.18);
      --green: #32D74B;
      --green-bg: rgba(48, 209, 88, 0.16);
      --shadow: 0 14px 36px rgba(0, 0, 0, 0.36), 0 1px 2px rgba(0, 0, 0, 0.25);
      --card-shadow: 0 4px 18px rgba(0, 0, 0, 0.22);
    }
    * { box-sizing: border-box; }
    html, body {
      margin: 0;
      padding: 0;
      background: var(--bg);
      color: var(--text);
      font-family: -apple-system, BlinkMacSystemFont, "SF Pro Display", "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
      -webkit-font-smoothing: antialiased;
      line-height: 1.5;
      transition: background-color 180ms ease, color 180ms ease;
    }
    .wrap {
      max-width: 960px;
      margin: 0 auto;
      padding: 40px 20px 56px;
    }
    .nav {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      flex-wrap: wrap;
      margin-bottom: 44px;
    }
    .nav-right {
      display: flex;
      align-items: center;
      gap: 10px;
    }
    .brand {
      display: flex;
      align-items: center;
      gap: 12px;
      font-weight: 600;
      font-size: 16px;
      letter-spacing: -0.01em;
    }
    .pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 6px 12px;
      border-radius: 999px;
      background: var(--green-bg);
      color: var(--green);
      font-size: 13px;
      font-weight: 600;
    }
    .pill-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: #34C759;
    }
    .theme-btn {
      display: inline-flex;
      align-items: center;
      gap: 7px;
      padding: 7px 13px;
      border-radius: 999px;
      border: 1px solid var(--border);
      background: var(--surface);
      color: var(--text);
      font-size: 13px;
      font-weight: 600;
      font-family: inherit;
      cursor: pointer;
      transition: transform 110ms ease, background-color 140ms ease, border-color 140ms ease;
    }
    .theme-btn:hover { background: var(--surface-hover); }
    .theme-btn:active { transform: scale(0.97); }
    .hero {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: var(--radius-lg);
      box-shadow: var(--shadow);
      padding: 48px 40px;
      text-align: center;
      margin-bottom: 24px;
      transition: background-color 180ms ease, border-color 180ms ease;
    }
    .hero h1 {
      margin: 0 0 14px;
      font-size: clamp(30px, 5vw, 44px);
      font-weight: 700;
      letter-spacing: -0.03em;
      line-height: 1.12;
    }
    .hero p {
      margin: 0 auto 30px;
      max-width: 620px;
      font-size: 17px;
      color: var(--text-secondary);
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: 12px;
      margin-bottom: 18px;
    }
    .btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      gap: 10px;
      padding: 14px 24px;
      border-radius: 12px;
      font-size: 15px;
      font-weight: 600;
      text-decoration: none;
      transition: transform 110ms ease, background-color 140ms ease, box-shadow 140ms ease;
      cursor: pointer;
    }
    .btn:active { transform: scale(0.98); }
    .btn-primary {
      background: var(--blue);
      color: #FFFFFF;
      box-shadow: 0 6px 18px rgba(0, 122, 255, 0.25);
    }
    .btn-primary:hover {
      background: var(--blue-hover);
      box-shadow: 0 8px 22px rgba(0, 122, 255, 0.32);
    }
    .btn-secondary {
      background: var(--surface-soft);
      color: var(--text);
      border: 1px solid var(--border);
    }
    .btn-secondary:hover { background: var(--surface-hover); }
    .meta {
      font-size: 13px;
      color: var(--text-secondary);
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 16px;
      margin-bottom: 24px;
    }
    @media (max-width: 720px) {
      .hero { padding: 36px 22px; }
      .grid { grid-template-columns: 1fr; }
    }
    .card {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: var(--radius-md);
      padding: 24px;
      box-shadow: var(--card-shadow);
      transition: background-color 180ms ease, border-color 180ms ease;
    }
    .card-icon {
      width: 38px;
      height: 38px;
      border-radius: 10px;
      background: var(--blue-tint);
      color: var(--blue);
      display: grid;
      place-items: center;
      margin-bottom: 14px;
    }
    .card h3 {
      margin: 0 0 6px;
      font-size: 16px;
      font-weight: 600;
      letter-spacing: -0.01em;
    }
    .card p {
      margin: 0;
      font-size: 14px;
      color: var(--text-secondary);
    }
    .steps {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: var(--radius-md);
      padding: 26px 28px;
      margin-bottom: 32px;
      transition: background-color 180ms ease, border-color 180ms ease;
    }
    .steps h2 {
      margin: 0 0 18px;
      font-size: 17px;
      font-weight: 600;
      letter-spacing: -0.01em;
    }
    .step-list {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: 18px;
    }
    @media (max-width: 720px) {
      .step-list { grid-template-columns: 1fr; }
    }
    .step {
      display: flex;
      align-items: flex-start;
      gap: 12px;
    }
    .step-num {
      flex: 0 0 26px;
      height: 26px;
      border-radius: 50%;
      background: var(--surface-soft);
      color: var(--text);
      font-size: 13px;
      font-weight: 700;
      display: grid;
      place-items: center;
    }
    .step strong {
      display: block;
      font-size: 14px;
      margin-bottom: 2px;
    }
    .step span {
      font-size: 13px;
      color: var(--text-secondary);
    }
    .install-notice {
      background: var(--surface-soft);
      border: 1px solid var(--border);
      border-radius: var(--radius-md);
      padding: 20px 24px;
      margin-bottom: 32px;
      color: var(--text-secondary);
      font-size: 14px;
    }
    .install-notice h2 {
      margin: 0 0 8px;
      color: var(--text);
      font-size: 16px;
      font-weight: 600;
    }
    .install-notice ol { margin: 0; padding-left: 1.4em; }
    .install-notice li + li { margin-top: 6px; }
    .install-notice strong { color: var(--text); }
    .integrity {
      margin-top: 14px;
      padding-top: 12px;
      border-top: 1px solid var(--border);
    }
    .integrity summary {
      color: var(--text);
      font-weight: 600;
      cursor: pointer;
    }
    .hash-entry { margin-top: 10px; }
    .hash-value {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      gap: 6px 10px;
    }
    .hash-value code {
      min-width: 0;
      overflow-wrap: anywhere;
      font-family: ui-monospace, Consolas, monospace;
      font-size: 13px;
    }
    .copy-btn { padding: 4px 10px; }
    footer {
      border-top: 1px solid var(--border);
      padding-top: 22px;
      text-align: center;
      font-size: 13px;
      color: var(--text-secondary);
      display: flex;
      flex-direction: column;
      gap: 4px;
    }
    footer strong {
      color: var(--text);
      font-weight: 600;
    }
  </style>
</head>
<body>
  <div class="wrap">
    <header class="nav">
      <div class="brand">
        <img class="brand-icon" src="/favicon.svg" width="36" height="36" alt="" />
        <span>TOTVS WebAgent Manager</span>
      </div>
      <div class="nav-right">
        <div class="pill">
          <span class="pill-dot"></span>
          <span>${version} · Windows 10/11</span>
        </div>
        <button id="themeToggle" class="theme-btn" type="button" aria-label="Cambiar entre tono claro y tono oscuro"></button>
      </div>
    </header>

    <section class="hero">
      <h1>Gestiona todos tus TOTVS WebAgent sin conflictos.</h1>
      <p>
        Cambia entre clientes, ambientes y versiones de WebAgent en un clic.
        Incluye protección automática de puertos de Windows y actualizaciones integradas.
      </p>
      <div class="actions">
        <a class="btn btn-primary" href="/download/full">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="7 10 12 15 17 10"/>
            <line x1="12" y1="15" x2="12" y2="3"/>
          </svg>
          <span>Descargar instalador completo (${fullMb})</span>
        </a>
        <a class="btn btn-secondary" href="/download/setup">
          <span>Instalador ligero (${setupMb})</span>
        </a>
      </div>
      <div class="meta">
        Recomendado para primera instalación: <strong>Instalador completo</strong> (ya incluye las versiones de WebAgent listas para usar).
      </div>
    </section>

    <section class="grid">
      <div class="card">
        <div class="card-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <rect x="2" y="3" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="17" x2="12" y2="21"/>
          </svg>
        </div>
        <h3>Multi-cliente y multi-ambiente</h3>
        <p>Organiza tus servidores de Producción y Desarrollo con puertos y versiones independientes, y abre cada ambiente en un clic.</p>
      </div>

      <div class="card">
        <div class="card-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>
          </svg>
        </div>
        <h3>Auto-reparación de puertos (Error 10013)</h3>
        <p>Detecta automáticamente puertos bloqueados o reservados por Windows/WinNAT y los libera y protege de forma persistente.</p>
      </div>

      <div class="card">
        <div class="card-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <polyline points="23 4 23 10 17 10"/><path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10"/>
          </svg>
        </div>
        <h3>Actualizaciones automáticas</h3>
        <p>Recibe nuevas versiones directamente desde la aplicación conservando intactos tus clientes, configuraciones y versiones instaladas.</p>
      </div>

      <div class="card">
        <div class="card-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
            <path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="9" y1="15" x2="15" y2="15"/>
          </svg>
        </div>
        <h3>Instalación limpia y desinstalador propio</h3>
        <p>Sin scripts sueltos ni configuraciones manuales. Se instala en segundos y limpia el protocolo del sistema si decides desinstalarlo.</p>
      </div>
    </section>

    <section class="steps">
      <h2>Cómo empezar</h2>
      <div class="step-list">
        <div class="step">
          <div class="step-num">1</div>
          <div>
            <strong>Descarga el instalador</strong>
            <span>Usa el instalador completo si es tu primera vez en el equipo.</span>
          </div>
        </div>
        <div class="step">
          <div class="step-num">2</div>
          <div>
            <strong>Instala en segundos</strong>
            <span>Ejecuta el archivo y sigue el asistente estándar de Windows.</span>
          </div>
        </div>
        <div class="step">
          <div class="step-num">3</div>
          <div>
            <strong>Configura y conéctate</strong>
            <span>Agrega tus clientes/ambientes y lánzalos directamente desde la app.</span>
          </div>
        </div>
      </div>
    </section>

    <section class="install-notice" aria-labelledby="install-notice-title">
      <h2 id="install-notice-title">Primera instalación en Windows</h2>
      <ol>
        <li>Si Chrome, Edge o Brave muestra un aviso porque el instalador es nuevo y carece de firma comercial, selecciona <strong>Conservar</strong> o <strong>Descargar de todos modos</strong>.</li>
        <li>Si Windows SmartScreen muestra «Windows protegió su PC», selecciona <strong>Más información</strong> y luego <strong>Ejecutar de todas formas</strong>.</li>
        <li>Las próximas versiones se descargan e instalan desde <strong>Buscar actualizaciones</strong> dentro de la app, sin volver a pasar por el aviso del navegador.</li>
      </ol>
      <details class="integrity">
        <summary>Verificación de integridad (SHA-256)</summary>
        <div class="hash-entry">
          <strong>WebAgentManager-Full-Setup.exe</strong>
          <div class="hash-value">
            <code id="full-sha256">${info.fullSha256}</code>
            <button class="theme-btn copy-btn" type="button" data-copy-hash="full-sha256" aria-describedby="full-sha256" aria-live="polite">Copiar</button>
          </div>
        </div>
        <div class="hash-entry">
          <strong>WebAgentManager-Setup.exe</strong>
          <div class="hash-value">
            <code id="setup-sha256">${info.setupSha256}</code>
            <button class="theme-btn copy-btn" type="button" data-copy-hash="setup-sha256" aria-describedby="setup-sha256" aria-live="polite">Copiar</button>
          </div>
        </div>
      </details>
    </section>

    <footer>
      <div>Desarrollado por <strong>José Andrés Cruz</strong></div>
      <div>© 2026 José Andrés Cruz · Todos los derechos reservados · TOTVS WebAgent Manager ${version}</div>
    </footer>
  </div>
  <script>
    (function() {
      var btn = document.getElementById("themeToggle");
      var moonSvg = '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/></svg>';
      var sunSvg = '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="5"/><line x1="12" y1="1" x2="12" y2="3"/><line x1="12" y1="21" x2="12" y2="23"/><line x1="4.22" y1="4.22" x2="5.64" y2="5.64"/><line x1="18.36" y1="18.36" x2="19.78" y2="19.78"/><line x1="1" y1="12" x2="3" y2="12"/><line x1="21" y1="12" x2="23" y2="12"/><line x1="4.22" y1="19.78" x2="5.64" y2="18.36"/><line x1="18.36" y1="5.64" x2="19.78" y2="4.22"/></svg>';
      function sync() {
        var isDark = document.documentElement.getAttribute("data-theme") === "dark";
        btn.innerHTML = (isDark ? sunSvg : moonSvg) + "<span>" + (isDark ? "Claro" : "Oscuro") + "</span>";
      }
      btn.addEventListener("click", function() {
        var next = document.documentElement.getAttribute("data-theme") === "dark" ? "light" : "dark";
        document.documentElement.setAttribute("data-theme", next);
        try { localStorage.setItem("wam-theme", next); } catch (e) {}
        sync();
      });
      sync();
    })();
    document.querySelectorAll("[data-copy-hash]").forEach(function(button) {
      var reset;
      button.addEventListener("click", async function() {
        var hash = document.getElementById(button.dataset.copyHash);
        try {
          await navigator.clipboard.writeText(hash.textContent);
          button.textContent = "Copiado";
        } catch {
          button.textContent = "No se pudo copiar";
        }
        clearTimeout(reset);
        reset = setTimeout(function() { button.textContent = "Copiar"; }, 1500);
      });
    });
  </script>
</body>
</html>`;
}

async function proxyDownload(url, filename) {
  const upstream = await fetch(url, {
    redirect: "follow",
    headers: { "User-Agent": "WebAgentManager-Landing/1.0" }
  });
  if (!upstream.ok || !upstream.body) {
    return new Response("No se pudo obtener el instalador en este momento.", { status: 502 });
  }
  const headers = new Headers();
  headers.set("Content-Type", "application/octet-stream");
  headers.set("Content-Disposition", 'attachment; filename="' + filename + '"');
  headers.set("Cache-Control", "public, max-age=300");
  const len = upstream.headers.get("content-length");
  if (len) headers.set("Content-Length", len);
  return new Response(upstream.body, { status: 200, headers });
}

export default {
  async fetch(request) {
    const url = new URL(request.url);
    const path = url.pathname.replace(/\/+$/, "") || "/";

    if (request.method === "GET" && path === "/favicon.svg") {
      return new Response(BRAND_ICON, {
        headers: {
          "Content-Type": "image/svg+xml; charset=utf-8",
          "Cache-Control": "public, max-age=86400"
        }
      });
    }

    if (request.method === "GET" && path === "/favicon.ico") {
      return Response.redirect(url.origin + "/favicon.svg", 302);
    }

    if (path === "/") {
      const info = await getLatestReleaseInfo();
      return new Response(renderHtml(info), {
        status: 200,
        headers: {
          "Content-Type": "text/html; charset=utf-8",
          "Cache-Control": "public, max-age=120"
        }
      });
    }

    if (path === "/api/latest") {
      const info = await getLatestReleaseInfo();
      const payload = {
        tag_name: info.version,
        body: info.notes || "",
        html_url: url.origin + "/",
        assets: [
          {
            name: "WebAgentManager-Setup.exe",
            size: info.setupSize,
            browser_download_url: url.origin + "/download/setup"
          },
          {
            name: "WebAgentManager-Full-Setup.exe",
            size: info.fullSize,
            browser_download_url: url.origin + "/download/full"
          }
        ]
      };
      return new Response(JSON.stringify(payload), {
        status: 200,
        headers: {
          "Content-Type": "application/json; charset=utf-8",
          "Cache-Control": "public, max-age=120"
        }
      });
    }

    if (path === "/download/full") {
      const info = await getLatestReleaseInfo();
      return proxyDownload(info.fullUrl, "WebAgentManager-Full-Setup.exe");
    }

    if (path === "/download/setup") {
      const info = await getLatestReleaseInfo();
      return proxyDownload(info.setupUrl, "WebAgentManager-Setup.exe");
    }

    return Response.redirect(url.origin + "/", 302);
  }
};
