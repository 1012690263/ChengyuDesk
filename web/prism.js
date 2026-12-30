(() => {
  'use strict';

  // Prism Curved-Space 3D Engine (High-FPS GPU Compositor Pipeline)
  // - Directly writes GPU-composited `element.style.transform` ONLY on dirty cards
  // - Zero inherited CSS custom-property writes per frame (avoids full subtree style recalc)
  // - Pre-rasterized `.prism-fx` / `.prism-spot` specular glare moved purely by translate3d + opacity
  // - Auto-sleeps to 0% CPU/GPU when springs settle

  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
  const lerp = (a, b, t) => a + (b - a) * t;

  const cards = new Map();
  let pointer = { x: 0, y: 0, active: false, down: false };
  let rafId = 0;
  let frameCount = 0;
  let lastTs = 0;
  let reducedMotion = false;
  let layoutDirty = true;
  let lastPersp = 0;
  let lastGlowFlag = null;
  let railButtons = [];
  let railHot = false;
  let laneObserver = null;
  const observedSizes = new WeakMap();
  let matrixEditing = false;
  let matrixDragIdx = -1;

  function prefNum(key, fallback) {
    if (typeof state !== 'undefined' && state?.prefs && typeof state.prefs[key] === 'number') {
      return state.prefs[key];
    }
    return fallback;
  }

  function prefBool(key, fallback) {
    if (typeof state !== 'undefined' && state?.prefs && typeof state.prefs[key] === 'boolean') {
      return state.prefs[key];
    }
    return fallback;
  }

  function getSettings() {
    const animate = prefBool('animate', true) && !reducedMotion;
    const curve = clamp(prefNum('curve', 78), 0, 100) / 100;
    const tilt = animate ? clamp(prefNum('tilt', 85), 0, 100) / 100 : 0;
    const prismGlow = prefBool('prismGlow', true);
    const editing = document.body.classList.contains('editing');
    return { animate, curve, tilt, prismGlow, editing };
  }

  // Measure resting layout box relative to viewport without feedback from the element's own 3D transform.
  function measureBaseBox(el) {
    const lane = el.closest?.('.lane, #floats');
    const zoom = lane ? (parseFloat(getComputedStyle(lane).zoom) || 1) : 1;
    const w = (el.offsetWidth || 1) * zoom;
    const h = (el.offsetHeight || 1) * zoom;
    let x = 0;
    let y = 0;
    let node = el;
    while (node && node !== document.body && node !== document.documentElement) {
      const z = node.closest?.('.lane, #floats') ? zoom : 1;
      x += (node.offsetLeft || 0) * z;
      y += (node.offsetTop || 0) * z;
      const parent = node.offsetParent;
      if (parent) {
        x -= (parent.scrollLeft || 0) * z;
        y -= (parent.scrollTop || 0) * z;
      }
      if (node.classList?.contains('lane')) {
        const scrollY = parseFloat(node.style.getPropertyValue('--lane-scroll')) || 0;
        y -= scrollY * zoom;
      }
      node = parent;
    }
    return { left: x, top: y, width: w, height: h, cx: x + w / 2, cy: y + h / 2 };
  }

  function classifyRole(el) {
    if (el.classList.contains('prism-matrix-shell')) return 'matrixShell';
    if (el.classList.contains('prism-matrix-cell')) return 'matrixCell';
    if (el.classList.contains('gameCard')) return 'gameCard';
    if (el.classList.contains('gallery-strip')) return 'galleryStrip';
    if (el.classList.contains('gallery-time')) return 'galleryTime';
    if (el.classList.contains('sticker') || el.classList.contains('fw-sticker')) return 'sticker';
    if ((el.classList.contains('shelfItem') && el.closest('.stars')) || el.classList.contains('fw-bubble') || (el.classList.contains('tile') && el.closest('.group[data-shape="bubbles"]'))) return 'starTile';
    return 'panel';
  }

  function ensureGlareLayer(el, role) {
    if (role === 'sticker' || role === 'matrixShell' || role === 'galleryStrip') return null;
    let fx = el.querySelector(':scope > .prism-fx');
    if (!fx) {
      fx = document.createElement('span');
      fx.className = 'prism-fx';
      fx.setAttribute('aria-hidden', 'true');
      const spot = document.createElement('i');
      spot.className = 'prism-spot';
      fx.appendChild(spot);
      el.appendChild(fx);
    }
    return { fx, spot: fx.firstElementChild };
  }

  function computeRestingPose(entry, s) {
    const { role, base } = entry;
    const vw = Math.max(1, window.innerWidth);
    const vh = Math.max(1, window.innerHeight);
    const cx = vw / 2;
    const cy = vh / 2;
    const u = clamp((base.cx - cx) / cx, -1.15, 1.15);
    const v = clamp((base.cy - cy) / cy, -1.15, 1.15);
    const curve = s.curve;

    if (role === 'matrixShell') {
      return { rx: 0, ry: 0, z: 18, sc: 1 };
    }
    if (role === 'matrixCell') {
      return {
        rx: v * 4.5 * curve,
        ry: -u * 9.5 * curve,
        z: 10 + u * u * 16 * curve,
        sc: 1
      };
    }
    if (role === 'gameCard') {
      return {
        rx: v * 4.8 * curve,
        ry: -u * 22.5 * curve,
        z: 16 + u * u * 42 * curve,
        sc: 1
      };
    }
    if (role === 'galleryStrip') {
      return {
        rx: v * 4.2 * curve,
        ry: -u * 18 * curve,
        z: 14 + u * u * 34 * curve,
        sc: 1
      };
    }
    if (role === 'starTile') {
      return {
        rx: v * 5.6 * curve,
        ry: -u * 21.5 * curve,
        z: 16 + u * u * 36 * curve,
        sc: 1
      };
    }

    const maxYaw = role === 'sticker' ? 20 : 23.5;
    return {
      rx: v * 5.8 * curve,
      ry: -u * maxYaw * curve,
      z: 14 + u * u * 40 * curve,
      sc: 1
    };
  }

  function applyRootStyles(s) {
    const persp = Math.round(lerp(1500, 950, s.curve));
    if (persp !== lastPersp) {
      lastPersp = persp;
      document.documentElement.style.setProperty('--prism-persp', persp + 'px');
    }
    if (s.prismGlow !== lastGlowFlag) {
      lastGlowFlag = s.prismGlow;
      document.documentElement.classList.toggle('no-prism', !s.prismGlow);
    }
  }

  function writeTransform(entry, force = false) {
    const rx = Math.round(entry.rx * 20) / 20;
    const ry = Math.round(entry.ry * 20) / 20;
    const z = Math.round(entry.z * 5) / 5;
    const sc = Math.round(entry.sc * 2000) / 2000;

    if (
      !force &&
      rx === entry.lrx &&
      ry === entry.lry &&
      z === entry.lz &&
      sc === entry.lsc
    ) {
      return;
    }
    entry.lrx = rx;
    entry.lry = ry;
    entry.lz = z;
    entry.lsc = sc;

    let tf = `translate3d(0,0,${z}px) rotateX(${rx}deg) rotateY(${ry}deg)`;
    if (entry.rz) tf += ` rotateZ(${entry.rz}deg)`;
    if (sc !== 1) tf += ` scale(${sc})`;
    entry.el.style.transform = tf;
  }

  function writeGlare(entry, force = false) {
    if (!entry.glare) return;
    const op = Math.round(entry.glow * 100) / 100;
    const sx = Math.round(entry.sx);
    const sy = Math.round(entry.sy);
    if (!force && op === entry.lop && sx === entry.lsx && sy === entry.lsy) return;
    if (op !== entry.lop || force) {
      entry.lop = op;
      entry.glare.fx.style.opacity = op > 0.01 ? String(op) : '0';
    }
    if (op > 0.01 && (sx !== entry.lsx || sy !== entry.lsy || force)) {
      entry.lsx = sx;
      entry.lsy = sy;
      entry.glare.spot.style.transform = `translate3d(${sx}px,${sy}px,0)`;
    }
  }

  function refreshTargets() {
    const stage = document.getElementById('stage');
    if (!stage) return;

    for (const [el] of cards) {
      if (!el.isConnected) cards.delete(el);
    }

    const selector = [
      '#stage .panel',
      '#stage .stars .shelfItem',
      '#stage .group[data-shape="bubbles"] .tile',
      '#stage .gameCard',
      '#stage .gallery-strip',
      '#stage .gallery-time',
      '#stage .prism-matrix-shell',
      '#stage .prism-matrix-cell'
    ].join(',');

    const nodes = stage.querySelectorAll(selector);
    const s = getSettings();
    applyRootStyles(s);

    nodes.forEach(el => {
      if (el.classList.contains('stars') || el.dataset.shape === 'bubbles') return;
      el.classList.add('prism-card');
      const role = classifyRole(el);
      if (role === 'starTile') el.classList.add('stars-tile');
      const base = measureBaseBox(el);
      const rz = el.classList.contains('free-widget')
        ? Number(el.dataset.tilt || 0)
        : (role === 'sticker'
          ? (el === el.parentElement?.firstElementChild ? -3.5 : 3.5)
          : 0);

      let entry = cards.get(el);
      if (!entry) {
        entry = {
          el,
          role,
          base,
          rz,
          glare: ensureGlareLayer(el, role),
          rx: 0, ry: 0, z: 0, sc: 1,
          vrx: 0, vry: 0, vz: 0, vsc: 0,
          sx: base.width * 0.5, sy: base.height * 0.5,
          glow: 0,
          lrx: NaN, lry: NaN, lz: NaN, lsc: NaN,
          lop: -1, lsx: NaN, lsy: NaN,
          hot: false,
          active: false,
          rest: null
        };
        const rest = computeRestingPose(entry, s);
        entry.rest = rest;
        entry.rx = rest.rx;
        entry.ry = rest.ry;
        entry.z = rest.z;
        entry.sc = rest.sc;
        cards.set(el, entry);
        writeTransform(entry, true);
        writeGlare(entry, true);
      } else {
        entry.role = role;
        entry.base = base;
        entry.rz = rz;
        if (!entry.glare) entry.glare = ensureGlareLayer(el, role);
        entry.rest = computeRestingPose(entry, s);
      }
    });

    railButtons = [...document.querySelectorAll('#top #pins button')];
    if (laneObserver) {
      stage.querySelectorAll('.lane, .winlist, .group').forEach(n => {
        if (!observedSizes.has(n)) {
          observedSizes.set(n, n.offsetHeight);
          laneObserver.observe(n);
        }
      });
    }
    layoutDirty = false;
    if (!rafId && stepPhysics(1 / 60)) {
      kick();
    }
  }

  function stepPhysics(dt) {
    const s = getSettings();
    applyRootStyles(s);

    let anyMoving = false;
    const stiffness = 220;
    const damping = 19.5;
    const subDt = Math.min(dt, 0.032);
    const lightEase = 1 - Math.exp(-16 * subDt);
    const zen = document.body.classList.contains('zen');

    for (const [el, entry] of cards) {
      if (!el.isConnected) {
        cards.delete(el);
        continue;
      }

      if (s.editing && el.classList.contains('moving')) {
        entry.base = measureBaseBox(el);
        entry.rest = computeRestingPose(entry, s);
      } else if (!entry.rest) {
        entry.rest = computeRestingPose(entry, s);
      }

      const rest = entry.rest;
      let targetRx = rest.rx;
      let targetRy = rest.ry;
      let targetZ = rest.z + (s.editing && el.classList.contains('moving') ? 26 : 0);
      let targetSc = rest.sc * (s.editing && el.classList.contains('moving') ? 1.03 : 1);
      let targetGlow = 0;
      let targetSx = entry.sx;
      let targetSy = entry.sy;
      let isHot = false;

      if (pointer.active && !s.editing && !zen) {
        const b = entry.base;
        const pad = entry.role === 'matrixCell' ? 0 : 6;
        const inside =
          pointer.x >= b.left - pad &&
          pointer.x <= b.left + b.width + pad &&
          pointer.y >= b.top - pad &&
          pointer.y <= b.top + b.height + pad;

        if (inside) {
          isHot = true;
          const dx = pointer.x - b.cx;
          const dy = pointer.y - b.cy;
          const nx = clamp(dx / Math.max(1, b.width * 0.5), -1, 1);
          const ny = clamp(dy / Math.max(1, b.height * 0.5), -1, 1);

          let tiltY = 14.5;
          let tiltX = 11.5;
          let liftZ = 28;
          let liftSc = 1.024;

          if (entry.role === 'matrixShell') {
            tiltY = 12.5; tiltX = 10.5; liftZ = 16; liftSc = 1.01;
          } else if (entry.role === 'matrixCell') {
            tiltY = 11; tiltX = 9; liftZ = 34; liftSc = 1.045;
          } else if (entry.role === 'gameCard') {
            tiltY = 16; tiltX = 12; liftZ = 40; liftSc = 1.042;
          } else if (entry.role === 'galleryStrip') {
            tiltY = 6.5; tiltX = 5.5; liftZ = 18; liftSc = 1.014;
          } else if (entry.role === 'starTile' || entry.role === 'sticker') {
            tiltY = 18; tiltX = 15; liftZ = 32; liftSc = 1.055;
          }

          const press = pointer.down ? 0.55 : 1;
          targetRy += -nx * tiltY * s.tilt * press;
          targetRx += ny * tiltX * s.tilt * press;
          targetZ += (liftZ - (pointer.down ? 14 : 0)) * s.tilt;
          targetSc = 1 + (liftSc - 1) * s.tilt * press;
          targetGlow = s.prismGlow ? 0.92 : 0;
          targetSx = clamp(pointer.x - b.left, 0, b.width);
          targetSy = clamp(pointer.y - b.top, 0, b.height);
        } else if (entry.role !== 'matrixCell' && s.prismGlow) {
          // Subtle proximity specular light bleed on immediate neighbors without forcing
          // 6 simultaneous backdrop-filter 3D re-blurs on high-DPI displays.
          const qx = Math.max(b.left - pointer.x, 0, pointer.x - (b.left + b.width));
          const qy = Math.max(b.top - pointer.y, 0, pointer.y - (b.top + b.height));
          const distSq = qx * qx + qy * qy;
          if (distSq < 12100) { // 110px radius
            const t = 1 - Math.sqrt(distSq) / 110;
            targetGlow = t * t * 0.28;
            targetSx = clamp(pointer.x - b.left, -30, b.width + 30);
            targetSy = clamp(pointer.y - b.top, -30, b.height + 30);
          }
        }
      }

      // Fast skip: if card has settled at its current target (even while hovered with stationary cursor!),
      // skip spring math & DOM writes so idle CPU/GPU drops to 0.00% on 165Hz/2.5K displays!
      const settled =
        entry.hot === isHot &&
        Math.abs(targetRx - entry.rx) < 0.025 &&
        Math.abs(targetRy - entry.ry) < 0.025 &&
        Math.abs(targetZ - entry.z) < 0.06 &&
        Math.abs(targetSc - entry.sc) < 0.0004 &&
        Math.abs(entry.vrx) < 0.05 &&
        Math.abs(entry.vry) < 0.05 &&
        Math.abs(entry.vz) < 0.08 &&
        Math.abs(targetGlow - entry.glow) < 0.01 &&
        (targetGlow < 0.01 || (Math.abs(targetSx - entry.sx) < 0.5 && Math.abs(targetSy - entry.sy) < 0.5));

      if (settled) {
        if (entry.active) {
          entry.rx = targetRx;
          entry.ry = targetRy;
          entry.z = targetZ;
          entry.sc = targetSc;
          entry.glow = targetGlow;
          entry.sx = targetSx;
          entry.sy = targetSy;
          entry.vrx = entry.vry = entry.vz = entry.vsc = 0;
          writeTransform(entry);
          writeGlare(entry);
          entry.active = false;
          el.classList.remove('prism-active');
        }
        continue;
      }

      if (!entry.active) {
        entry.active = true;
        el.classList.add('prism-active');
      }

      const ax = (targetRx - entry.rx) * stiffness - entry.vrx * damping;
      const ay = (targetRy - entry.ry) * stiffness - entry.vry * damping;
      const az = (targetZ - entry.z) * stiffness - entry.vz * damping;
      const asc = (targetSc - entry.sc) * stiffness - entry.vsc * damping;

      entry.vrx += ax * subDt;
      entry.vry += ay * subDt;
      entry.vz += az * subDt;
      entry.vsc += asc * subDt;

      entry.rx += entry.vrx * subDt;
      entry.ry += entry.vry * subDt;
      entry.z += entry.vz * subDt;
      entry.sc += entry.vsc * subDt;

      entry.glow = lerp(entry.glow, targetGlow, lightEase);
      entry.sx = lerp(entry.sx, targetSx, lightEase);
      entry.sy = lerp(entry.sy, targetSy, lightEase);

      if (entry.hot !== isHot) {
        entry.hot = isHot;
        el.classList.toggle('prism-lit', isHot);
        if (entry.role === 'matrixCell') {
          el.classList.toggle('prism-cell-hot', isHot);
        }
      }

      writeTransform(entry);
      writeGlare(entry);
      anyMoving = true;
    }

    return anyMoving;
  }

  function frame(ts) {
    rafId = 0;
    frameCount++;
    if (document.hidden || window.__sleeping) { lastTs = 0; return; }
    if (layoutDirty) refreshTargets();
    const dt = lastTs ? clamp((ts - lastTs) / 1000, 0.004, 0.05) : 1 / 60;
    lastTs = ts;
    const stillActive = stepPhysics(dt);
    if (stillActive) {
      rafId = requestAnimationFrame(frame);
    } else {
      lastTs = 0;
    }
  }

  function kick() {
    if (!rafId) {
      lastTs = 0;
      rafId = requestAnimationFrame(frame);
    }
  }

  function onPointerMove(e) {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.active = true;
    if (e.clientX < 96 || railHot) updateRailWave(e);
    kick();
  }

  function onPointerLeave() {
    pointer.active = false;
    pointer.down = false;
    if (railHot) resetRailWave();
    kick();
  }

  function onPointerDown(e) {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.active = true;
    pointer.down = true;
    kick();
  }

  function onPointerUp() {
    pointer.down = false;
    kick();
  }

  function updateRailWave(e) {
    if (!railButtons.length || document.body.classList.contains('editing')) return;
    if (e.clientX > 88) {
      resetRailWave();
      return;
    }
    railHot = true;
    for (let i = 0; i < railButtons.length; i++) {
      const btn = railButtons[i];
      const br = btn.getBoundingClientRect();
      const dist = Math.abs(e.clientY - (br.top + br.height * 0.5));
      const t = Math.max(0, 1 - dist / 92);
      const ease = t * t * (3 - 2 * t);
      btn.style.transform = ease > 0.01
        ? `translate3d(0,0,0) scale(${(1 + ease * 0.18).toFixed(3)})`
        : '';
    }
  }

  function resetRailWave() {
    railHot = false;
    for (let i = 0; i < railButtons.length; i++) {
      if (railButtons[i].style.transform) railButtons[i].style.transform = '';
    }
  }

  function bindVirtualLaneScroll() {
    document.addEventListener('wheel', e => {
      if (document.body.classList.contains('editing') || document.body.classList.contains('zen')) return;
      const lane = e.target.closest?.('.lane');
      if (!lane) return;
      const maxScroll = Math.max(0, lane.scrollHeight - lane.clientHeight);
      if (maxScroll <= 2) return;
      const cur = parseFloat(lane.style.getPropertyValue('--lane-scroll')) || 0;
      const next = clamp(cur + e.deltaY * 0.65, 0, maxScroll);
      if (Math.abs(next - cur) > 0.5) {
        e.stopPropagation();
        lane.style.setProperty('--lane-scroll', next.toFixed(1) + 'px');
        layoutDirty = true;
        kick();
      }
    }, { passive: true, capture: true });
  }

  // =========================================================================
  // 3D DYNAMIC GLASS MATRIX ("3D 动态桌面" — Custom Cols x Rows + Per-Cell Edit)
  // =========================================================================
  function collectMatrixSeed(count) {
    const apps = [];
    const others = [];
    const seen = new Set();
    const push = it => {
      if (!it || !it.path) return;
      const key = it.path.toLowerCase();
      if (seen.has(key)) return;
      seen.add(key);
      if (it.kind === 'app') apps.push({ ...it });
      else others.push({ ...it });
    };
    if (typeof state !== 'undefined' && state?.shelf) {
      for (const arr of [state.shelf.stars, state.shelf.side, state.shelf.rail, state.shelf.keys]) {
        (arr || []).forEach(push);
      }
    }
    if (typeof home === 'function') {
      for (const g of home().groups) {
        for (const it of (typeof itemsFor === 'function' ? itemsFor(g) : g.items || [])) push(it);
      }
    }
    if (typeof ctx !== 'undefined' && ctx?.desktop) ctx.desktop.forEach(push);
    if (typeof toolItems === 'function') toolItems().forEach(push);
    return [...apps, ...others].slice(0, count);
  }

  function ensureMatrixSlots(total) {
    if (typeof state === 'undefined' || !state) return collectMatrixSeed(total);
    if (!Array.isArray(state.matrixSlots)) {
      state.matrixSlots = collectMatrixSeed(Math.max(16, total));
    }
    if (state.matrixSlots.length < total) {
      const used = new Set(state.matrixSlots.filter(Boolean).map(i => i.path.toLowerCase()));
      const extras = collectMatrixSeed(total + 16).filter(i => !used.has(i.path.toLowerCase()));
      while (state.matrixSlots.length < total) {
        state.matrixSlots.push(extras.shift() || null);
      }
    }
    return state.matrixSlots;
  }

  function renderMatrix(stageEl) {
    const legacy = clamp(prefNum('matrixSize', 3), 2, 4);
    const cols = clamp(prefNum('matrixCols', legacy), 2, 6);
    const rows = clamp(prefNum('matrixRows', legacy), 2, 5);
    const total = cols * rows;
    const slots = ensureMatrixSlots(total);

    const setGrid = (c, r) => {
      if (typeof state !== 'undefined' && state?.prefs) {
        state.prefs.matrixCols = clamp(c, 2, 6);
        state.prefs.matrixRows = clamp(r, 2, 5);
        state.prefs.matrixSize = state.prefs.matrixCols === state.prefs.matrixRows ? clamp(state.prefs.matrixCols, 2, 4) : 3;
        if (typeof save === 'function') save();
      }
      renderMatrix(stageEl);
      if (typeof loadIcons === 'function') loadIcons();
      refreshTargets();
    };

    const setSlot = (idx, item) => {
      slots[idx] = item ? { ...item } : null;
      if (typeof save === 'function') save();
      renderMatrix(stageEl);
      if (typeof loadIcons === 'function') loadIcons();
      refreshTargets();
    };

    const pickForSlot = idx => {
      if (typeof search === 'function') {
        search(null, it => setSlot(idx, it));
      }
    };

    const dense = Math.max(cols, rows) >= 5 ? 'dense' : (cols <= 2 && rows <= 2 ? '2' : (cols >= 4 || rows >= 4 ? '4' : '3'));
    stageEl.innerHTML = `
      <div class="prism-matrix-stage ${matrixEditing ? 'is-editing' : ''}">
        <div class="prism-matrix-hud">
          <div class="prism-hud-badge"><i></i><span>3D 动态桌面</span></div>
          <div class="prism-size-switch" role="tablist" aria-label="快捷尺寸">
            ${[[2,2,'2×2'],[3,3,'3×3'],[4,4,'4×4']].map(([c,r,lbl]) =>
              `<button type="button" data-mpreset="${c}x${r}" class="${cols===c&&rows===r?'active':''}">${lbl}</button>`
            ).join('')}
          </div>
          <div class="prism-dim-ctrl" title="自定义列数 × 行数">
            <span>列</span>
            <button type="button" data-mc="-1" ${cols<=2?'disabled':''}>−</button>
            <b>${cols}</b>
            <button type="button" data-mc="1" ${cols>=6?'disabled':''}>+</button>
            <em>×</em>
            <span>行</span>
            <button type="button" data-mr="-1" ${rows<=2?'disabled':''}>−</button>
            <b>${rows}</b>
            <button type="button" data-mr="1" ${rows>=5?'disabled':''}>+</button>
          </div>
          <button type="button" class="prism-edit-btn ${matrixEditing?'active':''}" id="mEditBtn">${matrixEditing?'完成编辑':'自定义格子'}</button>
        </div>
        <div class="prism-matrix-shell" data-size="${dense}" style="--mcols:${cols};--mrows:${rows}">
          ${Array.from({ length: total }, (_, i) => {
            const it = slots[i];
            if (!it) {
              return `<button type="button" class="prism-matrix-cell is-empty" data-midx="${i}" title="点击添加应用或文件到此格">
                <span class="prism-empty-plus">+</span>
                <span class="prism-matrix-label">添加应用</span>
              </button>`;
            }
            return `<button type="button" class="prism-matrix-cell" draggable="true" data-midx="${i}" title="${esc(it.name)}（右键可更换或清空）">
              ${icon(it)}
              <span class="prism-matrix-label">${esc(it.name)}</span>
              ${matrixEditing ? '<span class="prism-cell-badge" data-mclear="1" title="清空此格">×</span>' : ''}
            </button>`;
          }).join('')}
        </div>
      </div>`;

    stageEl.querySelectorAll('[data-mpreset]').forEach(btn => {
      btn.onclick = () => {
        const [c, r] = btn.dataset.mpreset.split('x').map(Number);
        setGrid(c, r);
      };
    });
    stageEl.querySelectorAll('[data-mc]').forEach(btn => {
      btn.onclick = () => setGrid(cols + Number(btn.dataset.mc), rows);
    });
    stageEl.querySelectorAll('[data-mr]').forEach(btn => {
      btn.onclick = () => setGrid(cols, rows + Number(btn.dataset.mr));
    });
    const editBtn = stageEl.querySelector('#mEditBtn');
    if (editBtn) {
      editBtn.onclick = () => {
        matrixEditing = !matrixEditing;
        renderMatrix(stageEl);
        if (typeof loadIcons === 'function') loadIcons();
        refreshTargets();
      };
    }

    stageEl.querySelectorAll('.prism-matrix-cell').forEach((cell, i) => {
      const it = slots[i];
      const clearBadge = cell.querySelector('[data-mclear]');
      if (clearBadge) {
        clearBadge.onclick = e => { e.stopPropagation(); setSlot(i, null); };
      }
      if (!it || matrixEditing) {
        cell.onclick = e => {
          if (e.target.closest('[data-mclear]')) return;
          pickForSlot(i);
        };
      } else {
        if (typeof bindLaunch === 'function') bindLaunch(cell, () => openItem(it));
        else cell.onclick = () => openItem(it);
      }

      cell.oncontextmenu = e => {
        e.preventDefault();
        e.stopPropagation();
        if (typeof menu !== 'function') return;
        menu(e.clientX, e.clientY, [
          it && ['打开 ' + it.name, () => openItem(it), 'diagonal'],
          it && '-',
          ['从全盘应用选择 / 更换', () => pickForSlot(i), 'home'],
          ['浏览本地程序 / 文件', async () => { const [f] = await pick('files'); if (f) setSlot(i, f); }, 'file'],
          ['选择文件夹', async () => { const [f] = await pick('folder'); if (f) setSlot(i, f); }, 'folder'],
          it && ['更换图标', async () => { const [f] = await pick('image'); if (f) setSlot(i, { ...it, icon: f.path }); }, 'image'],
          it && '-',
          it && ['清空此格', () => setSlot(i, null), 'close']
        ]);
      };

      cell.ondragstart = e => {
        matrixDragIdx = i;
        e.dataTransfer.effectAllowed = 'move';
        e.dataTransfer.setData('text/plain', 'matrix:' + i);
      };
      cell.ondragover = e => { e.preventDefault(); cell.classList.add('hit'); };
      cell.ondragleave = () => cell.classList.remove('hit');
      cell.ondrop = async e => {
        e.preventDefault();
        e.stopPropagation();
        cell.classList.remove('hit');
        if (matrixDragIdx >= 0 && matrixDragIdx !== i) {
          const tmp = slots[i];
          slots[i] = slots[matrixDragIdx];
          slots[matrixDragIdx] = tmp;
          matrixDragIdx = -1;
          if (typeof save === 'function') save();
          renderMatrix(stageEl);
          if (typeof loadIcons === 'function') loadIcons();
          refreshTargets();
          return;
        }
        matrixDragIdx = -1;
        const files = [...(e.dataTransfer?.files || [])];
        if (files.length && typeof call === 'function') {
          const [dropped] = await call('drop', '', files);
          if (dropped) setSlot(i, dropped);
        }
      };
    });

    refreshTargets();
  }

  window.prismEngine = {
    refresh() {
      layoutDirty = true;
      refreshTargets();
    },
    renderMatrix,
    setPointer(x, y, active = true, down = false) {
      pointer.x = x;
      pointer.y = y;
      pointer.active = active;
      pointer.down = down;
      kick();
    },
    step(seconds = 1 / 30) {
      if (layoutDirty) refreshTargets();
      const steps = Math.max(1, Math.round(seconds / (1 / 60)));
      const dt = seconds / steps;
      for (let i = 0; i < steps; i++) stepPhysics(dt);
    },
    inspect(el) {
      const entry = cards.get(el);
      if (!entry) return null;
      return {
        role: entry.role,
        rx: Number(entry.rx.toFixed(2)),
        ry: Number(entry.ry.toFixed(2)),
        z: Number(entry.z.toFixed(2)),
        sc: Number(entry.sc.toFixed(4)),
        glow: Number(entry.glow.toFixed(3)),
        hot: entry.hot,
        base: entry.base
      };
    },
    cardCount() {
      return cards.size;
    },
    frameCount() {
      return frameCount;
    }
  };

  function boot() {
    const mq = window.matchMedia('(prefers-reduced-motion: reduce)');
    reducedMotion = mq.matches;
    mq.addEventListener?.('change', e => { reducedMotion = e.matches; kick(); });

    document.addEventListener('pointermove', onPointerMove, { passive: true });
    document.addEventListener('pointerdown', onPointerDown, { passive: true });
    document.addEventListener('pointerup', onPointerUp, { passive: true });
    document.addEventListener('pointerleave', onPointerLeave, { passive: true });
    window.addEventListener('blur', onPointerLeave);
    window.addEventListener('resize', () => {
      layoutDirty = true;
      requestAnimationFrame(() => refreshTargets());
    });
    if (typeof ResizeObserver === 'function') {
      laneObserver = new ResizeObserver(entries => {
        let changed = false;
        for (let i = 0; i < entries.length; i++) {
          const target = entries[i].target;
          const h = target.offsetHeight;
          const prev = observedSizes.get(target);
          if (prev === undefined || Math.abs(h - prev) > 1) {
            observedSizes.set(target, h);
            changed = true;
          }
        }
        if (changed) {
          layoutDirty = true;
          kick();
        }
      });
    }
    bindVirtualLaneScroll();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot);
  } else {
    boot();
  }
})();
