/* AudioHub WebView2 UI — 第一版设备/设置页桥接 */
(function () {
  'use strict';

  const root = document.documentElement;
  const wv = window.chrome && window.chrome.webview;
  const $ = (s, r) => (r || document).querySelector(s);
  const $$ = (s, r) => Array.from((r || document).querySelectorAll(s));
  let S = null;

  const ACCENTS = {
    blue: '#4C8DFF', green: '#2FBF8F', purple: '#9B7BFF',
    orange: '#F09A3E', red: '#F26D6D'
  };
  const ACCENT_KEYS = Object.keys(ACCENTS);
  const ICONS = { phone: 'i-phone', tablet: 'i-tablet' };

  function esc(v) {
    return String(v == null ? '' : v).replace(/[&<>"']/g, c => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
  }

  function post(obj) {
    if (!wv) return;
    try { wv.postMessage(obj); } catch (e) { }
  }

  function cmd(o) { post(o); }

  /* ── navigation ─────────────────────────────────────────── */
  function go(view) {
    $$('.view').forEach(v => v.hidden = v.dataset.view !== view);
    $$('.nav').forEach(n => {
      if (n.dataset.target === view) n.setAttribute('aria-current', 'page');
      else n.removeAttribute('aria-current');
    });
  }
  $$('.nav').forEach(n => n.addEventListener('click', () => go(n.dataset.target)));

  /* ── window controls / drag ───────────────────────────────── */
  $$('[data-win]').forEach(b => b.addEventListener('click', () => post('win:' + b.dataset.win)));
  const drag = $('.tb-drag');
  if (drag) {
    drag.addEventListener('mousedown', e => { if (e.button === 0) post('win:drag'); });
    drag.addEventListener('dblclick', () => post('win:max'));
  }

  /* ── local theme / accent ─────────────────────────────────── */
  function setLocalTheme(mode) {
    root.dataset.theme = mode === 'light' ? 'light' : 'dark';
    $$('[data-theme-set]').forEach(b => {
      if (b.dataset.themeSet === mode) b.setAttribute('aria-pressed', 'true');
      else b.removeAttribute('aria-pressed');
    });
  }

  function setLocalAccent(hex) {
    root.style.setProperty('--accent', hex);
    $$('[data-accent]').forEach(b => {
      if (b.dataset.accent.toLowerCase() === hex.toLowerCase()) b.setAttribute('aria-pressed', 'true');
      else b.removeAttribute('aria-pressed');
    });
  }

  $$('[data-theme-set]').forEach(b => b.addEventListener('click', () => {
    const mode = b.dataset.themeSet;
    setLocalTheme(mode);
    cmd({ cmd: 'theme', mode: mode });
  }));

  $$('[data-accent]').forEach(b => b.addEventListener('click', () => {
    const hex = b.dataset.accent;
    setLocalAccent(hex);
    cmd({ cmd: 'accent', color: hex });
  }));

  /* ── device list render ───────────────────────────────────── */
  function deviceStatus(d) {
    if (d.busy) return d.busyText || '处理中…';
    if (d.running && d.mirror) return '投屏中';
    if (d.running) return '投音中';
    if (d.enabled) return '已开启 · 等待启动';
    return '在线 · 已关闭';
  }

  function deviceHtml(d) {
    const icon = ICONS[d.kind] || ICONS.phone;
    const activeAudio = d.running && !d.mirror;
    const activeMirror = d.running && d.mirror;
    const port = d.ip ? (d.ip + (d.address && d.address.indexOf(':') >= 0 ? ':' + d.address.split(':').pop() : '')) : '—';
    const detail = [d.model, port].filter(Boolean).join(' · ');
    return `
      <article class="device ${d.running ? 'on' : ''}" data-key="${esc(d.key)}">
        <div class="d-ico"><svg class="i"><use href="#${icon}"/></svg></div>
        <div>
          <div class="d-name">${esc(d.name)}
            <span class="dot ${d.online ? 'g' : ''}"></span>
            <span class="chip ${d.warn ? 'w' : ''}">${esc(deviceStatus(d))}</span>
            ${d.hotspot ? '<span class="chip a">热点</span>' : ''}
          </div>
          <div class="d-meta"><span class="mono">${esc(detail)}</span><span>·</span><span>${esc(d.net || '')}</span></div>
          ${d.warn ? `<div class="d-sub d-warn">${esc(d.net || '网络不在同一网段')}</div>` : ''}
        </div>
        <div class="vol">
          <svg class="i"><use href="#i-vol"/></svg>
          <input class="rng" data-vol="${esc(d.key)}" type="range" min="0" max="100" value="${Number(d.volume) || 0}" style="--p:${Number(d.volume) || 0}%">
          <b>${Number(d.volume) || 0}%</b>
        </div>
        <div class="d-actions">
          <button class="btn ${activeAudio ? 'active' : ''}" data-act="audio" data-key="${esc(d.key)}" ${d.busy ? 'disabled' : ''}>投音</button>
          <button class="btn ${activeMirror ? 'active' : ''}" data-act="mirror" data-key="${esc(d.key)}" ${d.busy ? 'disabled' : ''}>投屏</button>
          <button class="btn" data-act="qa" data-key="${esc(d.key)}" ${d.busy ? 'disabled' : ''}>音质</button>
          <button class="btn" data-act="qv" data-key="${esc(d.key)}" ${d.busy ? 'disabled' : ''}>画质</button>
          <button class="btn" data-act="connect" data-key="${esc(d.key)}" ${d.busy ? 'disabled' : ''}>连接</button>
          <button class="btn icon" data-act="details" data-key="${esc(d.key)}" title="设备配置" ${d.busy ? 'disabled' : ''}><svg class="i"><use href="#i-more"/></svg></button>
        </div>
      </article>`;
  }

  function renderDevices(s) {
    const list = $('#deviceList');
    const devs = s.devices || [];
    const sig = JSON.stringify(devs.map(d => [
      d.key, d.name, d.model, d.kind, d.warn, d.net, deviceStatus(d),
      d.busy, d.busyText, d.hotspot, d.running, d.mirror
    ]));
    if (!list.dataset.sig || list.dataset.sig !== sig) {
      list.innerHTML = devs.map(deviceHtml).join('');
      list.dataset.sig = sig;
    } else {
      devs.forEach(d => {
        const r = list.querySelector('[data-vol="' + CSS.escape(d.key) + '"]');
        if (!r || document.activeElement === r) return;
        const p = Number(d.volume) || 0;
        r.value = p;
        r.style.setProperty('--p', p + '%');
        const label = r.closest('.vol') && r.closest('.vol').querySelector('b');
        if (label) label.textContent = p + '%';
      });
    }
    const empty = $('#emptyTip');
    if (empty) empty.hidden = devs.length > 0;
    $('#devCount').textContent = devs.length;
    $('#summary').textContent = (s.online || 0) + ' 台设备在线 · ' + (s.running || 0) + ' 路转发';
    $('#navCount').textContent = (s.online || 0);
  }

  function netTitle(n) {
    if (n.usbSharing) return 'USB 网络共享';
    if (n.ssid) return n.ssid;
    return n.wireless ? (n.name || 'Wi-Fi') : '以太网';
  }

  function renderNetworks(s) {
    const list = $('#netList');
    const nets = s.networks || [];
    if (!nets.length) {
      list.innerHTML = '<div class="empty" style="border:0;padding:10px 0;text-align:left">未检测到可用网络</div>';
      $('#netPill').textContent = '无网络';
      return;
    }
    $('#netPill').textContent = nets.length > 1 ? '多网络 · ' + nets.length : netTitle(nets[0]);
    $('#pcName').textContent = (s.pcName || '电脑') + ' · ' + (nets[0].ip || '');
    const navNet = $('#netNavCount');
    if (navNet) navNet.textContent = nets.length;
    list.innerHTML = nets.map(n => `
      <div class="net-row">
        <div><b>${esc(netTitle(n))}</b><span class="net-sub">${esc(n.description || (n.wireless ? 'Wi-Fi 网卡' : '有线网卡'))}</span></div>
        <span class="mono">${esc(n.ip || '')}</span>
        <span class="mono">${esc(n.gateway || '')}</span>
        <span>${esc(n.band || '')}${n.signal ? ' · ' + esc(n.signal) : ''}</span>
      </div>`).join('');
    const warn = $('#netWarning');
    if (warn) {
      warn.hidden = !s.netWarning;
      warn.textContent = s.netWarning || '';
    }
  }

  function renderTopology(s) {
    const devs = s.devices || [];
    const nets = s.networks || [];
    const mode = (s.settings && s.settings.networkMode) || 'auto';
    const modeLabel = mode === 'lan' ? '局域网' : mode === 'hotspot' ? '手机热点' : '自动';
    $('#topoPill').textContent = modeLabel;
    $('#topoSummary').textContent = devs.length + ' 台设备 · ' + nets.length + ' 个网络';

    const devHtml = devs.length ? devs.map(d => `
      <div class="topo-node">
        <span class="t-ico"><svg class="i"><use href="#${ICONS[d.kind] || ICONS.phone}"/></svg></span>
        <div><b>${esc(d.name)}</b><small>${esc(d.connection || '')} · ${esc(d.ip || '')}</small></div>
      </div>`).join('') : '<div class="topo-empty">未发现设备</div>';

    const netHtml = nets.length ? nets.map(n => `
      <div class="topo-node">
        <span class="t-ico"><svg class="i"><use href="#${n.usbSharing ? 'i-devices' : 'i-cast'}"/></svg></span>
        <div><b>${esc(netTitle(n))}</b><small>${esc(n.description || n.ip || '')}</small></div>
      </div>`).join('') : '<div class="topo-empty">未检测到网络</div>';

    const leftLabel = !devs.length ? '' : (devs.every(d => d.connection === 'USB') ? 'USB' :
      (devs.every(d => d.connection !== 'USB') ? 'Wi-Fi' : '混合'));
    const rightLabel = nets.length > 1 ? '多出口' :
      (!nets.length ? '' : nets[0].usbSharing ? 'USB' : 'Wi-Fi');
    const pcIp = nets.map(n => n.ip).filter(Boolean).join(' / ');

    $('#topology').innerHTML = `
      <div class="topo-col">${devHtml}</div>
      <div class="topo-link"><span class="line"></span><b>${esc(leftLabel)}</b><span class="line"></span></div>
      <div class="topo-col"><div class="topo-node pc">
        <span class="t-ico"><svg class="i"><use href="#i-monitor"/></svg></span>
        <div><b>${esc(s.pcName || '电脑')}</b><small>${esc(pcIp || '无网络')}</small></div>
      </div></div>
      <div class="topo-link"><span class="line"></span><b>${esc(rightLabel)}</b><span class="line"></span></div>
      <div class="topo-col">${netHtml}</div>`;
  }

  function renderSettings(s) {
    const set = s.settings || {};
    const sw = $('#stopMirrorSwitch');
    if (sw) sw.setAttribute('aria-checked', set.stopMirrorOnWindowClose ? 'true' : 'false');
    const sel = $('#audioSelect');
    if (sel) {
      const want = set.audioOutputs || ['Windows 默认输出'];
      const options = want.map(x => `<option>${esc(x)}</option>`).join('');
      if (sel.innerHTML !== options) sel.innerHTML = options;
      if (set.audioOutput) sel.value = set.audioOutput;
    }
    $$('[data-theme-set]').forEach(b => {
      if (b.dataset.themeSet === (s.theme || 'dark')) b.setAttribute('aria-pressed', 'true');
      else b.removeAttribute('aria-pressed');
    });
    const key = s.accent || 'blue';
    setLocalAccent(ACCENTS[key] || (String(key).startsWith('#') ? key : ACCENTS.blue));
    $$('[data-net-mode]').forEach(b => {
      if (b.dataset.netMode === (set.networkMode || 'auto')) b.setAttribute('aria-pressed', 'true');
      else b.removeAttribute('aria-pressed');
    });
  }

  function renderHistory(s) {
    const list = $('#historyList');
    const hist = s.history || [];
    const empty = $('#historyEmpty');
    $('#histCount').textContent = hist.length;
    if (empty) empty.hidden = hist.length > 0;
    if (!hist.length) {
      if (list) list.innerHTML = '';
      return;
    }
    const sig = JSON.stringify(hist.map(h => [h.key, h.name, h.address, h.lastSeen, h.online]));
    if (list && list.dataset.sig === sig) return;
    if (list) {
      list.innerHTML = hist.map(h => `
        <div class="hist-row">
          <div class="h-ico"><svg class="i"><use href="#${ICONS[h.emoji === '📟' ? 'tablet' : 'phone']}"/></svg></div>
          <div><b>${esc(h.name || h.model || '设备')} ${h.online ? '<span class="chip g">在线</span>' : ''}</b>
            <small>${esc(h.model || '')} · ${esc(h.address || 'USB')}</small></div>
          <div class="h-time">${esc((h.lastSeen || '').replace('T', ' '))}<br>${Number(h.count) || 0} 次</div>
          <div class="h-actions">
            <button class="btn" data-act="histconnect" data-addr="${esc(h.address || '')}">连接</button>
            <button class="btn" data-act="histremove" data-key="${esc(h.key)}">删除</button>
          </div>
        </div>`).join('');
      list.dataset.sig = sig;
    }
  }

  function applyState(s) {
    if (!s || !s.devices) return;
    S = s;
    $$('.js-ver').forEach(e => e.textContent = s.version || 'AudioHub');
    root.dataset.theme = s.dark ? 'dark' : 'light';
    renderNetworks(s);
    renderTopology(s);
    renderDevices(s);
    renderHistory(s);
    renderSettings(s);
    $('#statusLeft').textContent = s.status || s.steps || '';
    $('#statusLeft').classList.toggle('warn', !!s.statusWarn);
    $('#statusRight').textContent = '在线 ' + (s.online || 0) + ' 台 · 转发 ' + (s.running || 0) + ' 路';
  }

  /* ── actions ──────────────────────────────────────────────── */
  document.addEventListener('click', e => {
    const b = e.target.closest('[data-act]');
    if (!b) return;
    const act = b.dataset.act;
    const key = b.dataset.key || (b.closest('.device') && b.closest('.device').dataset.key);
    if (act === 'refresh') cmd({ cmd: 'refresh' });
    else if (act === 'scanlan') cmd({ cmd: 'scanlan' });
    else if (act === 'all-off') cmd({ cmd: 'all', on: false });
    else if (act === 'add') cmd({ cmd: 'add' });
    else if (act === 'audio') cmd({ cmd: 'mode', key: key, mirror: false });
    else if (act === 'mirror') cmd({ cmd: 'mode', key: key, mirror: true });
    else if (act === 'qa') cmd({ cmd: 'qa', key: key });
    else if (act === 'qv') cmd({ cmd: 'qv', key: key });
    else if (act === 'connect') cmd({ cmd: 'connect', key: key });
    else if (act === 'details') cmd({ cmd: 'details', key: key });
    else if (act === 'mini') cmd({ cmd: 'mini' });
    else if (act === 'histconnect') cmd({ cmd: 'histconnect', address: b.dataset.addr || '', key: key });
    else if (act === 'histremove') cmd({ cmd: 'histremove', key: b.dataset.key || '' });
    else if (act === 'paircode') cmd({ cmd: 'paircode' });
    else if (act === 'qr') { const f = $('#qrFile'); if (f) f.click(); }
  });

  let volTimer = 0;
  document.addEventListener('input', e => {
    const r = e.target.closest('[data-vol]');
    if (!r) return;
    const p = Number(r.value) || 0;
    r.style.setProperty('--p', p + '%');
    const label = r.closest('.vol') && r.closest('.vol').querySelector('b');
    if (label) label.textContent = p + '%';
    clearTimeout(volTimer);
    volTimer = setTimeout(() => cmd({ cmd: 'volume', key: r.dataset.vol, value: p }), 80);
  });

  const stopSwitch = $('#stopMirrorSwitch');
  if (stopSwitch) stopSwitch.addEventListener('click', () => {
    const on = stopSwitch.getAttribute('aria-checked') !== 'true';
    stopSwitch.setAttribute('aria-checked', on ? 'true' : 'false');
    cmd({ cmd: 'setting', stopMirror: on });
  });

  $$('[data-net-mode]').forEach(b => b.addEventListener('click', () => {
    const mode = b.dataset.netMode;
    $$('[data-net-mode]').forEach(x => {
      if (x === b) x.setAttribute('aria-pressed', 'true');
      else x.removeAttribute('aria-pressed');
    });
    cmd({ cmd: 'networkMode', mode: mode });
  }));

  const audioSelect = $('#audioSelect');
  if (audioSelect) audioSelect.addEventListener('change', () => {
    cmd({ cmd: 'setting', audioOutput: audioSelect.value });
  });

  const tipBox = $('#tipBox');
  const tipClose = $('#tipClose');
  const tipReset = $('#tipReset');
  try {
    if (tipBox && localStorage.getItem('ah-tip-closed') === '1') tipBox.hidden = true;
  } catch (e) { }
  if (tipClose) tipClose.addEventListener('click', () => {
    if (tipBox) tipBox.hidden = true;
    try { localStorage.setItem('ah-tip-closed', '1'); } catch (e) { }
  });
  if (tipReset) tipReset.addEventListener('click', () => {
    if (tipBox) tipBox.hidden = false;
    try { localStorage.removeItem('ah-tip-closed'); } catch (e) { }
  });

  const qrFile = $('#qrFile');
  if (qrFile) qrFile.addEventListener('change', () => {
    const file = qrFile.files && qrFile.files[0];
    if (!file) return;
    if (typeof jsQR !== 'function') { alert('二维码解码库未加载。'); return; }
    const url = URL.createObjectURL(file);
    const img = new Image();
    img.onload = () => {
      try {
        const max = 1400;
        const scale = Math.min(1, max / Math.max(img.width, img.height));
        const c = document.createElement('canvas');
        c.width = Math.max(1, Math.round(img.width * scale));
        c.height = Math.max(1, Math.round(img.height * scale));
        const ctx = c.getContext('2d', { willReadFrequently: true });
        ctx.drawImage(img, 0, 0, c.width, c.height);
        const imageData = ctx.getImageData(0, 0, c.width, c.height);
        const code = jsQR(imageData.data, c.width, c.height);
        if (code && code.data) cmd({ cmd: 'qrpair', payload: code.data });
        else alert('没有识别到二维码。请选择手机上「使用二维码配对设备」的完整截图。');
      } catch (e) {
        alert('二维码解析失败：' + e.message);
      } finally {
        URL.revokeObjectURL(url);
        qrFile.value = '';
      }
    };
    img.onerror = () => {
      URL.revokeObjectURL(url);
      qrFile.value = '';
      alert('无法读取图片。');
    };
    img.src = url;
  });

  /* ── host messages ────────────────────────────────────────── */
  if (wv) wv.addEventListener('message', e => applyState(e.data));

  const q = new URLSearchParams(location.search);
  if (q.get('view')) go(q.get('view'));

  /* 浏览器预览时的静态兜底 */
  if (!wv) {
    applyState({
      version: 'beta 1.7.5', theme: 'dark', dark: true, accent: 'blue',
      status: '预览模式 · 未连接后端', steps: '',
      pcName: '电脑', online: 0, running: 0,
      networks: [{ name: 'WLAN', ip: '192.168.1.2', gateway: '192.168.1.1', ssid: 'HomeWiFi', band: '5 GHz', signal: '92%', wireless: true }],
      devices: [],
      settings: { stopMirrorOnWindowClose: true, audioOutput: 'Windows 默认输出', audioOutputs: ['Windows 默认输出'] }
    });
  }
})();
