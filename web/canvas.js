// Coordinates are stored in world units. view.x/y is the point at the viewport centre.
(() => {
  'use strict';
  const paths = {
    note: 'M4 5a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v9l-7 7H6a2 2 0 0 1-2-2ZM13 21v-5a2 2 0 0 1 2-2h5M8 8h8M8 12h3',
    sketch: 'M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z',
    image: 'M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM3 17l5-5 4 4 4-5 5 6M14 8h.1',
    file: 'M14 3H6a1 1 0 0 0-1 1v16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V8ZM14 3v5h5M9 14h6M12 11v6',
    folder: 'M3 6a2 2 0 0 1 2-2h4l3 3h7a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2ZM3 10h18',
    minus: 'M5 12h14', plus: 'M5 12h14M12 5v14',
    fit: 'M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5M9 10h6v4H9Z',
    more: 'M5 12h.2M12 12h.2M19 12h.2',
    resize: 'M9 20 20 9M15 20l5-5',
    grip: 'M9 5h.1M9 12h.1M9 19h.1M15 5h.1M15 12h.1M15 19h.1',
    open: 'M6 18 18 6M7 6h11v11',
    pen: 'M17 3a2.8 2.8 0 0 1 4 4L8.5 19.5 3 21l1.5-5.5Z',
    highlighter: 'm9 11-6 6v3h9l3-3M22 12l-4.6 4.6a2 2 0 0 1-2.8 0l-5.2-5.2a2 2 0 0 1 0-2.8L14 4',
    arrow: 'M5 19 19 5M11 5h8v8',
    rect: 'M4 5a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2Z',
    ellipse: 'M12 4a8 8 0 1 0 0 16 8 8 0 1 0 0-16Z',
    text: 'M5 6h14M12 6v13M9 19h6',
    eraser: 'm7 21-4.3-4.3a2 2 0 0 1 0-2.8l9.9-9.9a2 2 0 0 1 2.8 0l5.7 5.7a2 2 0 0 1 0 2.8L13 21ZM22 21H7M5 11l9 9',
    undo: 'M9 14 4 9l5-5M4 9h10.5a5.5 5.5 0 0 1 0 11H11',
    redo: 'm15 14 5-5-5-5M20 9H9.5a5.5 5.5 0 0 0 0 11H13',
    paper: 'M4 4h16v16H4ZM9 4v16M15 4v16M4 9h16M4 15h16',
    download: 'M12 3v12m-5-5 5 5 5-5M4 20h16',
    trash: 'M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14M10 11v6M14 11v6',
    connect: 'M5 17a2 2 0 1 0 0 .1ZM19 7a2 2 0 1 0 0 .1ZM7 17c5 0 5-10 10-10',
    expand: 'M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5',
    shrink: 'M9 4v5H4M20 9h-5V4M15 20v-5h5M4 15h5v5'
  };
  const svg = name => '<svg class="ico" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="' +
    (name === 'more' || name === 'grip' ? 3.2 : 1.75) + '"><path d="' + paths[name] + '"/></svg>';
  const colors = ['暖杏', '薄荷', '浅蓝', '樱粉', '淡紫'];
  const paperModes = [
    { id: 'blank', name: '纯净白纸', bg: '#ffffff' },
    { id: 'dot', name: '点阵手帐纸', bg: '#fcfdff' },
    { id: 'grid', name: '工程方格纸', bg: '#fafcff' },
    { id: 'dark', name: '暗夜黑板', bg: '#151b2b' }
  ];
  const inkSwatchesLight = ['#1c212e', '#2563eb', '#e11d48', '#059669', '#d97706', '#7c3aed', '#0891b2'];
  const inkSwatchesDark = ['#f4f7ff', '#60a5fa', '#fb7185', '#34d399', '#fbbf24', '#c084fc', '#22d3ee'];
  const brushSizes = [
    { id: 'sm', label: '细笔触 / 小字号 / 小橡皮', size: 2.6, font: 14, erase: 12 },
    { id: 'md', label: '中笔触 / 中字号 / 中橡皮', size: 5.2, font: 19, erase: 22 },
    { id: 'lg', label: '粗笔触 / 大字号 / 大橡皮', size: 10.5, font: 28, erase: 38 }
  ];
  const clamp = (n, a, b) => Math.max(a, Math.min(n, b));
  const round1 = n => Math.round(n * 10) / 10;
  const el = (parent, cls, tag = 'div', text) => {
    const node = document.createElement(tag);
    node.className = cls;
    if (text !== undefined) node.textContent = text;
    parent.appendChild(node);
    return node;
  };
  function button(parent, icon, label, click) {
    const b = el(parent, 'cyc-button', 'button');
    b.type = 'button';
    b.title = label;
    b.setAttribute('aria-label', label);
    if (icon) b.innerHTML = svg(icon);
    b.onclick = click;
    return b;
  }

  const SKETCH_FONT = '"Segoe UI Variable", "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei", sans-serif';

  function measureTextBox(ctx, s) {
    const fs = s.fontSize || 19;
    const lh = Math.round(fs * 1.38);
    ctx.save();
    ctx.font = `500 ${fs}px ${SKETCH_FONT}`;
    const lines = String(s.text || '').split('\n');
    let maxW = 0;
    for (let i = 0; i < lines.length; i++) {
      maxW = Math.max(maxW, ctx.measureText(lines[i] || ' ').width);
    }
    ctx.restore();
    return { x: s.x, y: s.y, w: Math.max(24, maxW + 6), h: Math.max(lh, lines.length * lh), lh, lines };
  }

  function findTextAt(ctx, strokes, px, py) {
    for (let i = strokes.length - 1; i >= 0; i--) {
      const s = strokes[i];
      if (s.tool !== 'text' || !s.text) continue;
      const box = measureTextBox(ctx, s);
      if (px >= box.x - 6 && px <= box.x + box.w + 6 && py >= box.y - 4 && py <= box.y + box.h + 4) {
        return { index: i, stroke: s, box };
      }
    }
    return null;
  }

  function paintPaperBackground(ctx, paperId, w, h) {
    const mode = paperModes.find(m => m.id === paperId) || paperModes[0];
    ctx.save();
    ctx.fillStyle = mode.bg;
    ctx.fillRect(0, 0, w, h);
    if (paperId === 'dot') {
      ctx.fillStyle = 'rgba(148, 163, 184, 0.42)';
      const step = 22;
      for (let y = step; y < h; y += step) {
        for (let x = step; x < w; x += step) {
          ctx.beginPath();
          ctx.arc(x, y, 1.05, 0, Math.PI * 2);
          ctx.fill();
        }
      }
    } else if (paperId === 'grid') {
      const step = 24;
      ctx.strokeStyle = 'rgba(148, 163, 184, 0.22)';
      ctx.lineWidth = 1;
      ctx.beginPath();
      for (let x = step; x < w; x += step) { ctx.moveTo(x + 0.5, 0); ctx.lineTo(x + 0.5, h); }
      for (let y = step; y < h; y += step) { ctx.moveTo(0, y + 0.5); ctx.lineTo(w, y + 0.5); }
      ctx.stroke();
    }
    ctx.restore();
  }

  function drawStroke(ctx, s) {
    ctx.save();
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.strokeStyle = s.color || '#1c212e';
    ctx.fillStyle = s.color || '#1c212e';
    const baseSize = s.size || 4;

    if (s.tool === 'erase') {
      const pts = s.pts;
      if (pts && pts.length) {
        ctx.globalCompositeOperation = 'destination-out';
        ctx.strokeStyle = '#000';
        ctx.fillStyle = '#000';
        ctx.lineWidth = s.size || 20;
        ctx.beginPath();
        if (pts.length === 1) {
          ctx.arc(pts[0][0], pts[0][1], (s.size || 20) * 0.5, 0, Math.PI * 2);
          ctx.fill();
        } else {
          ctx.moveTo(pts[0][0], pts[0][1]);
          for (let i = 1; i < pts.length - 1; i++) {
            const mx = (pts[i][0] + pts[i + 1][0]) / 2;
            const my = (pts[i][1] + pts[i + 1][1]) / 2;
            ctx.quadraticCurveTo(pts[i][0], pts[i][1], mx, my);
          }
          const last = pts[pts.length - 1];
          ctx.lineTo(last[0], last[1]);
          ctx.stroke();
        }
      }
    } else if (s.tool === 'text') {
      if (s.text) {
        const fs = s.fontSize || 19;
        const lh = Math.round(fs * 1.38);
        ctx.font = `500 ${fs}px ${SKETCH_FONT}`;
        ctx.textBaseline = 'top';
        const lines = String(s.text).split('\n');
        for (let i = 0; i < lines.length; i++) {
          ctx.fillText(lines[i], s.x, s.y + i * lh);
        }
      }
    } else if (s.tool === 'highlighter') {
      const pts = s.pts;
      if (pts && pts.length) {
        ctx.globalAlpha = 0.34;
        ctx.lineWidth = baseSize * 3.5;
        ctx.beginPath();
        ctx.moveTo(pts[0][0], pts[0][1]);
        if (pts.length === 1) {
          ctx.lineTo(pts[0][0] + 0.1, pts[0][1] + 0.1);
        } else {
          for (let i = 1; i < pts.length - 1; i++) {
            const mx = (pts[i][0] + pts[i + 1][0]) / 2;
            const my = (pts[i][1] + pts[i + 1][1]) / 2;
            ctx.quadraticCurveTo(pts[i][0], pts[i][1], mx, my);
          }
          const last = pts[pts.length - 1];
          ctx.lineTo(last[0], last[1]);
        }
        ctx.stroke();
      }
    } else if (s.tool === 'pen') {
      const pts = s.pts;
      if (pts && pts.length === 1) {
        ctx.beginPath();
        ctx.arc(pts[0][0], pts[0][1], Math.max(1, baseSize * 0.5), 0, Math.PI * 2);
        ctx.fill();
      } else if (pts && pts.length > 1) {
        // C1-continuous pressure/velocity-tapered quadratic Bezier fountain pen
        for (let i = 1; i < pts.length; i++) {
          const pPrev = pts[i - 1], pCurr = pts[i];
          const startX = i === 1 ? pPrev[0] : (pts[i - 2][0] + pPrev[0]) / 2;
          const startY = i === 1 ? pPrev[1] : (pts[i - 2][1] + pPrev[1]) / 2;
          const endX = i === pts.length - 1 ? pCurr[0] : (pPrev[0] + pCurr[0]) / 2;
          const endY = i === pts.length - 1 ? pCurr[1] : (pPrev[1] + pCurr[1]) / 2;
          const weight = clamp(pCurr[2] ?? 1, 0.48, 1.38);
          ctx.lineWidth = Math.max(1, baseSize * weight);
          ctx.beginPath();
          ctx.moveTo(startX, startY);
          ctx.quadraticCurveTo(pPrev[0], pPrev[1], endX, endY);
          ctx.stroke();
        }
      }
    } else if (s.tool === 'arrow') {
      const dx = s.x2 - s.x1, dy = s.y2 - s.y1;
      const len = Math.hypot(dx, dy);
      if (len > 1) {
        ctx.lineWidth = baseSize;
        ctx.beginPath();
        ctx.moveTo(s.x1, s.y1);
        ctx.lineTo(s.x2, s.y2);
        ctx.stroke();
        const head = clamp(len * 0.24, baseSize * 2.8, baseSize * 5.2 + 12);
        const angle = Math.atan2(dy, dx);
        ctx.beginPath();
        ctx.moveTo(s.x2 - head * Math.cos(angle - 0.45), s.y2 - head * Math.sin(angle - 0.45));
        ctx.lineTo(s.x2, s.y2);
        ctx.lineTo(s.x2 - head * Math.cos(angle + 0.45), s.y2 - head * Math.sin(angle + 0.45));
        ctx.stroke();
      }
    } else if (s.tool === 'rect') {
      const x = Math.min(s.x1, s.x2), y = Math.min(s.y1, s.y2);
      const w = Math.abs(s.x2 - s.x1), h = Math.abs(s.y2 - s.y1);
      if (w > 1 && h > 1) {
        const r = Math.min(10, w / 4, h / 4);
        ctx.lineWidth = baseSize;
        ctx.beginPath();
        if (ctx.roundRect) ctx.roundRect(x, y, w, h, r);
        else ctx.rect(x, y, w, h);
        ctx.save();
        ctx.globalAlpha = 0.07;
        ctx.fill();
        ctx.restore();
        ctx.stroke();
      }
    } else if (s.tool === 'ellipse') {
      const cx = (s.x1 + s.x2) / 2, cy = (s.y1 + s.y2) / 2;
      const rx = Math.abs(s.x2 - s.x1) / 2, ry = Math.abs(s.y2 - s.y1) / 2;
      if (rx > 1 && ry > 1) {
        ctx.lineWidth = baseSize;
        ctx.beginPath();
        ctx.ellipse(cx, cy, rx, ry, 0, 0, Math.PI * 2);
        ctx.save();
        ctx.globalAlpha = 0.07;
        ctx.fill();
        ctx.restore();
        ctx.stroke();
      }
    }
    ctx.restore();
  }

  window.mountCanvas = function (host, data, api) {
    const root = el(host, 'cy-canvas');
    root.tabIndex = 0;
    root.setAttribute('aria-label', '无限画布');
    const world = el(root, 'cyc-world');
    const edgeSvg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    edgeSvg.setAttribute('class', 'cyc-edges');
    edgeSvg.innerHTML = '<defs><marker id="cyc-arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="6.5" markerHeight="6.5" orient="auto-start-reverse"><path d="M1 1.5 8.5 5 1 8.5z" fill="currentColor"/></marker></defs><g class="cyc-edge-list"></g>';
    world.appendChild(edgeSvg);
    const edgeGroup = edgeSvg.querySelector('.cyc-edge-list');
    const bar = el(root, 'cyc-bar glass');
    const nodes = new Map();
    const sketchCtrls = new Map();
    const deleted = [];
    let drag = null, selected = null, disposed = false, timer;
    let connectMode = false, connectFrom = null, fsCtrl = null;
    const width = () => root.clientWidth || innerWidth;
    const height = () => root.clientHeight || innerHeight;
    const v = data.view || (data.view = { x: 0, y: 0, z: 1 });
    if (!Array.isArray(data.edges)) data.edges = [];
    const edges = data.edges;
    const cid = () => 'c' + Math.random().toString(36).slice(2, 9);
    const save = () => { clearTimeout(timer); timer = setTimeout(() => api.save(), 180); };

    function point(clientX, clientY) {
      const rect = root.getBoundingClientRect();
      return { x: v.x + (clientX - rect.left - width()/2) / v.z,
               y: v.y + (clientY - rect.top - height()/2) / v.z };
    }
    function paint() {
      const x = width()/2 - v.x*v.z, y = height()/2 - v.y*v.z;
      world.style.transform = 'translate(' + x + 'px,' + y + 'px) scale(' + v.z + ')';
      let step = v.z * 28;
      while (step < 17) step *= 2;
      while (step > 43) step /= 2;
      root.style.backgroundSize = step + 'px ' + step + 'px';
      root.style.backgroundPosition = (x % step) + 'px ' + (y % step) + 'px';
      percent.textContent = Math.round(v.z * 100) + '%';
    }
    function zoom(z, centre = v) {
      const next = clamp(z, .08, 4), ratio = v.z / next;
      v.x = centre.x + (v.x - centre.x) * ratio;
      v.y = centre.y + (v.y - centre.y) * ratio;
      v.z = next;
      paint(); save();
      sketchCtrls.forEach(ctrl => ctrl.redraw());
    }
    function fit() {
      if (!cards.length) { v.x = v.y = 0; zoom(1); return; }
      const left = Math.min(...cards.map(c => c.x)), right = Math.max(...cards.map(c => c.x+c.w));
      const top = Math.min(...cards.map(c => c.y)), bottom = Math.max(...cards.map(c => c.y+c.h));
      v.x = (left + right)/2; v.y = (top + bottom)/2;
      zoom(Math.min(1.35, (width()-100)/(right-left), (height()-220)/(bottom-top)));
    }
    function note(x, y, text = '', color = 0) {
      return { id: cid(), type: 'note', x, y, w: 246, h: 178, color, text };
    }
    function sketch(x, y, paper = 'blank') {
      return { id: cid(), type: 'sketch', x, y, w: 500, h: 360, paper, strokes: [] };
    }
    function link(item, x, y) {
      return item.kind === 'image' ?
        { id: cid(), type: 'image', x, y, w: 246, h: 180, item } :
        { id: cid(), type: 'link', x, y, w: 246, h: 80, item };
    }
    if (!Array.isArray(data.cards)) {
      const x = Math.round(-width()*.41), y = Math.round(-height()*.26);
      data.cards = [note(x, y, '灵感随手记\n\n拖动空白处平移，滚轮缩放。\n支持 Ctrl + V 直接粘贴截图，\n点右下角可新建白纸画板或卡片连线。')];
      const pinned = (api.pinned || []).find(item => item.path && item.kind !== 'image');
      if (pinned) data.cards.push(link(pinned, x, y + 196));
      else if (width() > 800) data.cards.push(note(-x-246, y+65, '今日清单\n\n□  按 Ctrl + V 粘贴一张截图\n□  试试在画板上自由手绘', 1));
      save();
    }
    const cards = data.cards;
    cards.forEach(c => { if (!c.id) c.id = cid(); });

    function edgePath(a, b) {
      const ax = a.x + a.w / 2, ay = a.y + a.h / 2;
      const bx = b.x + b.w / 2, by = b.y + b.h / 2;
      const dx = bx - ax, dy = by - ay;
      let sx, sy, ex, ey, c1x, c1y, c2x, c2y;
      if (Math.abs(dx) >= Math.abs(dy)) {
        const right = dx >= 0;
        sx = right ? a.x + a.w : a.x;
        sy = ay;
        ex = right ? b.x : b.x + b.w;
        ey = by;
        const bend = Math.max(42, Math.abs(ex - sx) * 0.45);
        c1x = sx + (right ? bend : -bend); c1y = sy;
        c2x = ex + (right ? -bend : bend); c2y = ey;
      } else {
        const down = dy >= 0;
        sx = ax;
        sy = down ? a.y + a.h : a.y;
        ex = bx;
        ey = down ? b.y : b.y + b.h;
        const bend = Math.max(42, Math.abs(ey - sy) * 0.45);
        c1x = sx; c1y = sy + (down ? bend : -bend);
        c2x = ex; c2y = ey + (down ? -bend : bend);
      }
      return `M${round1(sx)} ${round1(sy)} C${round1(c1x)} ${round1(c1y)}, ${round1(c2x)} ${round1(c2y)}, ${round1(ex)} ${round1(ey)}`;
    }

    function paintEdges() {
      const byId = new Map(cards.map(c => [c.id, c]));
      edgeGroup.replaceChildren();
      for (let i = edges.length - 1; i >= 0; i--) {
        const e = edges[i];
        const a = byId.get(e.from), b = byId.get(e.to);
        if (!a || !b) continue;
        const d = edgePath(a, b);
        const g = document.createElementNS('http://www.w3.org/2000/svg', 'g');
        g.setAttribute('class', 'cyc-edge');
        const vis = document.createElementNS('http://www.w3.org/2000/svg', 'path');
        vis.setAttribute('class', 'cyc-edge-vis');
        vis.setAttribute('d', d);
        vis.setAttribute('marker-end', 'url(#cyc-arrow)');
        const hit = document.createElementNS('http://www.w3.org/2000/svg', 'path');
        hit.setAttribute('class', 'cyc-edge-hit');
        hit.setAttribute('d', d);
        hit.addEventListener('pointerdown', ev => ev.stopPropagation());
        hit.addEventListener('click', ev => {
          ev.stopPropagation();
          const idx = edges.indexOf(e);
          if (idx >= 0) { edges.splice(idx, 1); paintEdges(); save(); api.toast('已断开连线'); }
        });
        hit.addEventListener('contextmenu', ev => {
          ev.preventDefault(); ev.stopPropagation();
          api.menu(ev.clientX, ev.clientY, [['断开连线', () => {
            const idx = edges.indexOf(e);
            if (idx >= 0) { edges.splice(idx, 1); paintEdges(); save(); }
          }]]);
        });
        const title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
        title.textContent = '点击或右键断开连线';
        hit.appendChild(title);
        g.append(vis, hit);
        edgeGroup.appendChild(g);
      }
    }

    function setConnectMode(on, fromCard = null) {
      connectMode = on;
      if (connectFrom) nodes.get(connectFrom)?.classList.remove('cyc-connect-src');
      connectFrom = on ? fromCard : null;
      if (connectFrom) nodes.get(connectFrom)?.classList.add('cyc-connect-src');
      root.classList.toggle('cyc-connecting', connectMode);
      connectBtn?.classList.toggle('active', connectMode);
      if (on) {
        api.toast(connectFrom ? '请点击目标卡片完成连线（Esc 取消）' : '连线模式：先点起点卡片，再点目标卡片（Esc 退出）');
      }
    }

    function addEdge(fromCard, toCard) {
      if (!fromCard || !toCard || fromCard === toCard) return;
      if (!fromCard.id) fromCard.id = cid();
      if (!toCard.id) toCard.id = cid();
      if (!edges.some(e => e.from === fromCard.id && e.to === toCard.id)) {
        edges.push({ id: cid(), from: fromCard.id, to: toCard.id });
        paintEdges();
        save();
        api.toast('已建立卡片连线');
      }
      setConnectMode(false);
    }

    function layout(c) {
      const style = nodes.get(c).style;
      style.transform = 'translate(' + c.x + 'px,' + c.y + 'px)';
      style.width = c.w + 'px'; style.height = c.h + 'px';
      style.setProperty('--cyc-icon-size', Math.min(102, c.h-26, c.w*.29) + 'px');
      if (c.type === 'sketch') sketchCtrls.get(c)?.resize();
      if (edges.length) paintEdges();
    }
    function select(c) {
      if (selected) nodes.get(selected)?.classList.remove('cyc-selected');
      selected = c;
      if (c) nodes.get(c).classList.add('cyc-selected');
    }
    function remove(c) {
      const i = cards.indexOf(c);
      if (i < 0) return;
      if (fsCtrl && fsCtrl.card === c) fsCtrl.setFullscreen(false);
      const removedEdges = edges.filter(e => e.from === c.id || e.to === c.id);
      for (let k = edges.length - 1; k >= 0; k--) {
        if (edges[k].from === c.id || edges[k].to === c.id) edges.splice(k, 1);
      }
      cards.splice(i, 1); nodes.get(c).remove(); nodes.delete(c); sketchCtrls.delete(c);
      deleted.push({ card: c, edges: removedEdges });
      if (deleted.length > 20) deleted.shift();
      paintEdges();
      select(null); save(); root.focus({preventScroll:true});
      api.toast('已从画布移除，按 Ctrl + Z 撤销');
    }
    function restore() {
      const entry = deleted.pop();
      if (!entry) return;
      insert(entry.card);
      if (entry.edges?.length) { edges.push(...entry.edges); paintEdges(); save(); }
      api.loadIcons();
    }
    function edit(c) {
      const area = nodes.get(c).querySelector('textarea');
      if (!area) return;
      area.focus({preventScroll:true});
      area.setSelectionRange(area.value.length, area.value.length);
    }
    function cardMenu(c, x, y) {
      select(c);
      let options;
      if (c.type === 'note') {
        options = [['编辑便签', () => edit(c)], ['更换颜色', () => { colorize(c, (c.color+1)%colors.length); save(); }]];
      } else if (c.type === 'sketch') {
        const ctrl = sketchCtrls.get(c);
        options = [
          [ctrl?.isFullscreen() ? '退出全屏画板' : '全屏专注绘制', () => ctrl?.toggleFullscreen()],
          ['切换纸面（白纸/点阵/方格/黑板）', () => ctrl?.cyclePaper()],
          ['导出高清 PNG 图片', () => ctrl?.exportPng()],
          ['清空画纸', () => ctrl?.clear()]
        ];
      } else {
        options = [['打开', () => api.open(c.item)]];
      }
      options.push(['连线到其他卡片', () => setConnectMode(true, c)]);
      options.push(['从画布移除', () => remove(c)]);
      api.menu(x, y, options);
    }
    function colorize(c, index) {
      c.color = index;
      const node = nodes.get(c);
      node.dataset.tone = index;
      node.querySelectorAll('.cyc-swatch').forEach((b,i) => b.setAttribute('aria-pressed', String(index === i)));
    }

    function mountSketch(c, node) {
      if (!Array.isArray(c.strokes)) c.strokes = [];
      if (!c.paper) c.paper = 'blank';
      node.dataset.paper = c.paper;

      let tool = 'pen';
      let color = c.paper === 'dark' ? inkSwatchesDark[0] : inkSwatchesLight[0];
      let sizeIdx = 1;
      let size = brushSizes[sizeIdx].size;
      const undoStack = [];
      const redoStack = [];
      let activeStroke = null;
      let pointerId = null;
      let dragText = null;
      let editingText = null;
      let hoverPt = null;
      let lastPt = null;
      let lastTs = 0;

      // Offscreen ink buffer keeps partial destination-out erasing strictly on ink,
      // never erasing dot/grid/dark paper backgrounds!
      const inkCanvas = document.createElement('canvas');
      const inkCtx = inkCanvas.getContext('2d');

      const snapshot = () => c.strokes.map(s => ({ ...s, pts: s.pts ? s.pts.map(p => [...p]) : undefined }));
      const pushUndo = () => {
        undoStack.push(snapshot());
        if (undoStack.length > 40) undoStack.shift();
        redoStack.length = 0;
        syncButtons();
      };

      const head = el(node, 'cyc-head cyc-sketch-head');
      head.title = '拖动移动画板';
      const grip = el(head, 'cyc-sketch-grip', 'span');
      grip.innerHTML = svg('grip');

      const toolDefs = [
        ['pen', '钢笔（支持压感/速度笔锋）'],
        ['highlighter', '荧光笔'],
        ['arrow', '箭头（按住 Shift 吸附角度）'],
        ['rect', '矩形框（按住 Shift 正方形）'],
        ['ellipse', '椭圆/圆（按住 Shift 正圆）'],
        ['text', '文本框（点击输入，双击已写文字可再编辑，拖动可移动）'],
        ['eraser', '局部橡皮擦（按底部三档粗细调大小，仅擦除划过处）']
      ];
      const toolBtns = new Map();
      const toolGroup = el(head, 'cyc-sketch-tools');
      toolDefs.forEach(([id, label]) => {
        const b = button(toolGroup, id, label, () => setTool(id));
        b.classList.add('cyc-sk-btn');
        toolBtns.set(id, b);
      });

      const actions = el(head, 'cyc-sketch-actions');
      const undoBtn = button(actions, 'undo', '撤销笔画 (Ctrl + Z)', () => undoStroke());
      const redoBtn = button(actions, 'redo', '重做笔画 (Ctrl + Y)', () => redoStroke());
      const paperBtn = button(actions, 'paper', '切换纸面：纯净白纸 / 点阵 / 方格 / 黑板', () => cyclePaper());
      const fullBtn = button(actions, 'expand', '全屏专注绘制', () => toggleFullscreen());
      const exportBtn = button(actions, 'download', '导出高清 PNG 图片', () => exportPng());
      const clearBtn = button(actions, 'trash', '清空画纸', () => clearPaper());
      [undoBtn, redoBtn, paperBtn, fullBtn, exportBtn, clearBtn].forEach(b => b.classList.add('cyc-sk-btn'));
      let fullscreen = false, fsVeil = null;

      const wrap = el(node, 'cyc-sketch-wrap');
      const pad = el(wrap, 'cyc-sketch-pad', 'canvas');
      const ctx = pad.getContext('2d');
      const hint = el(wrap, 'cyc-sketch-hint', 'div', '自由手绘或点「T」输入文字 · 拖动顶部移动');

      // Bottom floating ink & brush dock
      const dock = el(wrap, 'cyc-sketch-dock');
      dock.onpointerdown = e => {
        e.stopPropagation();
        if (editingText && !e.target.matches('input')) e.preventDefault();
      };
      const swatchRow = el(dock, 'cyc-sketch-colors');
      const colorBtns = [];
      function buildSwatches() {
        swatchRow.replaceChildren();
        colorBtns.length = 0;
        const palette = c.paper === 'dark' ? inkSwatchesDark : inkSwatchesLight;
        palette.forEach(hex => {
          const b = el(swatchRow, 'cyc-ink-dot', 'button');
          b.type = 'button';
          b.title = '墨色 ' + hex;
          b.style.setProperty('--ink-c', hex);
          b.onclick = () => setColor(hex);
          colorBtns.push({ b, hex });
        });
        const customWrap = el(swatchRow, 'cyc-ink-custom', 'label');
        customWrap.title = '自定义颜色';
        const picker = el(customWrap, '', 'input');
        picker.type = 'color';
        picker.value = color;
        picker.oninput = () => setColor(picker.value);
        syncPalette();
      }

      el(dock, 'cyc-sketch-sep');
      const sizeRow = el(dock, 'cyc-sketch-sizes');
      const sizeBtns = [];
      brushSizes.forEach((item, idx) => {
        const b = el(sizeRow, 'cyc-size-dot', 'button');
        b.type = 'button';
        b.title = item.label;
        b.innerHTML = `<i style="width:${Math.round(item.size + 3)}px;height:${Math.round(item.size + 3)}px"></i>`;
        b.onclick = () => setSize(idx);
        sizeBtns.push({ b, idx });
      });

      function currentBrush() { return brushSizes[sizeIdx] || brushSizes[1]; }

      function syncPalette() {
        colorBtns.forEach(({ b, hex }) => b.classList.toggle('active', hex.toLowerCase() === color.toLowerCase()));
        sizeBtns.forEach(({ b, idx }) => b.classList.toggle('active', idx === sizeIdx));
      }

      function syncButtons() {
        toolBtns.forEach((b, id) => b.classList.toggle('active', id === tool));
        undoBtn.disabled = !undoStack.length;
        redoBtn.disabled = !redoStack.length;
        clearBtn.disabled = !c.strokes.length;
        hint.classList.toggle('hidden', c.strokes.length > 0 || !!activeStroke || !!editingText);
        pad.dataset.tool = tool;
        const pm = paperModes.find(m => m.id === c.paper) || paperModes[0];
        paperBtn.title = '当前纸面：' + pm.name + '（点击切换）';
      }

      function commitTextEditor() {
        if (!editingText) return;
        const ed = editingText;
        editingText = null;
        const text = ed.area.value.replace(/\s+$/, '');
        ed.area.remove();
        if (ed.editIndex >= 0) {
          pushUndo();
          if (text) {
            c.strokes[ed.editIndex] = { ...c.strokes[ed.editIndex], text, color: ed.color, fontSize: ed.fontSize };
          } else {
            c.strokes.splice(ed.editIndex, 1);
          }
          save();
        } else if (text) {
          pushUndo();
          c.strokes.push({ tool: 'text', x: ed.x, y: ed.y, color: ed.color, fontSize: ed.fontSize, text });
          save();
        }
        redraw();
      }

      function openTextEditor(x, y, existingIndex = -1) {
        commitTextEditor();
        const existing = existingIndex >= 0 ? c.strokes[existingIndex] : null;
        const edColor = existing ? existing.color : color;
        const edFont = existing ? (existing.fontSize || currentBrush().font) : currentBrush().font;
        const { w, h } = padSize();
        const px = round1(clamp(existing ? existing.x : x, 8, Math.max(8, w - 48)));
        const py = round1(clamp(existing ? existing.y : y, 8, Math.max(8, h - 32)));

        const area = el(wrap, 'cyc-sketch-editor', 'textarea');
        area.placeholder = '输入文字…';
        area.spellcheck = false;
        area.value = existing ? existing.text : '';
        area.style.left = px + 'px';
        area.style.top = py + 'px';
        area.style.color = edColor;
        area.style.fontSize = edFont + 'px';
        area.style.lineHeight = Math.round(edFont * 1.38) + 'px';
        area.style.maxWidth = Math.max(80, w - px - 10) + 'px';
        area.style.maxHeight = Math.max(40, h - py - 10) + 'px';

        const autoSize = () => {
          const lines = (area.value || '输入文字…').split('\n');
          const lh = Math.round(edFont * 1.38);
          ctx.save();
          ctx.font = `500 ${edFont}px ${SKETCH_FONT}`;
          let mw = 78;
          for (let i = 0; i < lines.length; i++) mw = Math.max(mw, ctx.measureText(lines[i]).width + 20);
          ctx.restore();
          area.style.width = Math.min(Math.max(84, w - px - 10), Math.ceil(mw)) + 'px';
          area.style.height = Math.min(Math.max(40, h - py - 10), Math.max(lh + 6, lines.length * lh + 8)) + 'px';
        };

        editingText = { area, x: px, y: py, color: edColor, fontSize: edFont, editIndex: existingIndex };
        area.oninput = autoSize;
        area.onpointerdown = e => e.stopPropagation();
        area.ondblclick = e => e.stopPropagation();
        area.onkeydown = e => {
          e.stopPropagation();
          if (e.isComposing) return;
          if (e.key === 'Escape' || (e.ctrlKey && e.key === 'Enter')) {
            e.preventDefault();
            commitTextEditor();
            root.focus({ preventScroll: true });
          }
        };
        area.onblur = () => {
          // Slight defer so clicking color/size dots doesn't abruptly destroy before applying
          setTimeout(() => { if (editingText && document.activeElement !== area) commitTextEditor(); }, 60);
        };
        autoSize();
        redraw();
        area.focus({ preventScroll: true });
        area.setSelectionRange(area.value.length, area.value.length);
      }

      function setTool(next) {
        commitTextEditor();
        tool = next;
        hoverPt = null;
        syncButtons();
        redraw();
      }
      function setColor(hex) {
        color = hex;
        if (editingText) {
          editingText.color = hex;
          editingText.area.style.color = hex;
          editingText.area.focus({ preventScroll: true });
        } else if (tool === 'eraser') {
          tool = 'pen';
        }
        syncPalette();
        syncButtons();
      }
      function setSize(idx) {
        sizeIdx = clamp(idx, 0, brushSizes.length - 1);
        size = currentBrush().size;
        if (editingText) {
          const fs = currentBrush().font;
          editingText.fontSize = fs;
          editingText.area.style.fontSize = fs + 'px';
          editingText.area.style.lineHeight = Math.round(fs * 1.38) + 'px';
          editingText.area.dispatchEvent(new Event('input'));
          editingText.area.focus({ preventScroll: true });
        }
        syncPalette();
        redraw();
      }

      function padSize() {
        if (fullscreen) {
          return { w: Math.max(320, wrap.clientWidth || Math.round(width() * 0.9)), h: Math.max(240, wrap.clientHeight || Math.round(height() * 0.82)) };
        }
        return { w: Math.max(120, c.w), h: Math.max(80, c.h - 40) };
      }

      function setFullscreen(on) {
        if (fullscreen === on) return;
        commitTextEditor();
        fullscreen = on;
        if (on) {
          if (fsCtrl && fsCtrl !== ctrl) fsCtrl.setFullscreen(false);
          fsCtrl = ctrl;
          fsVeil = el(root, 'cyc-fs-veil');
          fsVeil.onpointerdown = e => { if (e.target === fsVeil) setFullscreen(false); e.stopPropagation(); };
          fsVeil.ondblclick = e => e.stopPropagation();
          fsVeil.onwheel = e => e.stopPropagation();
          node.classList.add('cyc-sketch-fs');
          node.style.transform = '';
          node.style.width = '';
          node.style.height = '';
          fsVeil.appendChild(node);
          fullBtn.innerHTML = svg('shrink');
          fullBtn.title = '退出全屏画板 (Esc)';
          requestAnimationFrame(redraw);
        } else {
          if (fsCtrl === ctrl) fsCtrl = null;
          // Auto-expand card slightly if user drew beyond original card bounds while fullscreen
          let maxX = c.w, maxY = c.h - 40;
          for (let i = 0; i < c.strokes.length; i++) {
            const s = c.strokes[i];
            if (s.pts) for (let j = 0; j < s.pts.length; j++) { maxX = Math.max(maxX, s.pts[j][0] + 20); maxY = Math.max(maxY, s.pts[j][1] + 20); }
            if (s.x2 != null) { maxX = Math.max(maxX, s.x1 + 20, s.x2 + 20); maxY = Math.max(maxY, s.y1 + 20, s.y2 + 20); }
            if (s.tool === 'text') { maxX = Math.max(maxX, s.x + 120); maxY = Math.max(maxY, s.y + 40); }
          }
          c.w = Math.round(clamp(maxX, c.w, 1200));
          c.h = Math.round(clamp(maxY + 40, c.h, 900));
          node.classList.remove('cyc-sketch-fs');
          world.appendChild(node);
          fsVeil?.remove();
          fsVeil = null;
          fullBtn.innerHTML = svg('expand');
          fullBtn.title = '全屏专注绘制';
          layout(c);
          save();
        }
      }
      function toggleFullscreen() { setFullscreen(!fullscreen); }

      function renderInkLayer(targetCtx, w, h, dpr, skipIndex = -1) {
        targetCtx.setTransform(1, 0, 0, 1, 0, 0);
        targetCtx.clearRect(0, 0, Math.round(w * dpr), Math.round(h * dpr));
        targetCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
        for (let i = 0; i < c.strokes.length; i++) {
          if (i === skipIndex) continue;
          drawStroke(targetCtx, c.strokes[i]);
        }
        if (activeStroke) drawStroke(targetCtx, activeStroke);
      }

      function redraw() {
        const { w, h } = padSize();
        const dpr = Math.min(2.5, (window.devicePixelRatio || 1) * clamp(v.z, 1, 2));
        const bw = Math.round(w * dpr), bh = Math.round(h * dpr);
        if (pad.width !== bw || pad.height !== bh) {
          pad.width = bw;
          pad.height = bh;
          inkCanvas.width = bw;
          inkCanvas.height = bh;
        }
        renderInkLayer(inkCtx, w, h, dpr, editingText ? editingText.editIndex : -1);

        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        paintPaperBackground(ctx, c.paper, w, h);
        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.drawImage(inkCanvas, 0, 0);
        ctx.restore();

        // Live circular eraser cursor preview so user sees exact erase radius
        if (tool === 'eraser' && hoverPt) {
          const r = currentBrush().erase * 0.5;
          ctx.save();
          ctx.beginPath();
          ctx.arc(hoverPt.x, hoverPt.y, r, 0, Math.PI * 2);
          ctx.fillStyle = c.paper === 'dark' ? 'rgba(255,255,255,0.10)' : 'rgba(15,23,42,0.06)';
          ctx.fill();
          ctx.lineWidth = 1.25;
          ctx.strokeStyle = c.paper === 'dark' ? 'rgba(226,240,255,0.75)' : 'rgba(30,41,59,0.65)';
          ctx.stroke();
          ctx.restore();
        }
        syncButtons();
      }

      function cyclePaper() {
        commitTextEditor();
        const idx = paperModes.findIndex(m => m.id === c.paper);
        const prevDark = c.paper === 'dark';
        const next = paperModes[(idx + 1) % paperModes.length];
        c.paper = next.id;
        node.dataset.paper = c.paper;
        if (prevDark !== (c.paper === 'dark')) {
          if (color.toLowerCase() === inkSwatchesLight[0]) color = inkSwatchesDark[0];
          else if (color.toLowerCase() === inkSwatchesDark[0]) color = inkSwatchesLight[0];
        }
        buildSwatches();
        redraw();
        save();
        api.toast('画纸已切换为「' + next.name + '」');
      }

      function undoStroke() {
        commitTextEditor();
        if (!undoStack.length) return false;
        redoStack.push(snapshot());
        c.strokes = undoStack.pop();
        redraw();
        save();
        return true;
      }

      function redoStroke() {
        commitTextEditor();
        if (!redoStack.length) return false;
        undoStack.push(snapshot());
        c.strokes = redoStack.pop();
        redraw();
        save();
        return true;
      }

      function clearPaper() {
        commitTextEditor();
        if (!c.strokes.length) return;
        pushUndo();
        c.strokes = [];
        redraw();
        save();
        api.toast('已清空画纸，可按 Ctrl + Z 撤销');
      }

      async function exportPng() {
        commitTextEditor();
        if (!api.savePng) return;
        const { w, h } = padSize();
        const scale = 2;
        const off = document.createElement('canvas');
        off.width = Math.round(w * scale);
        off.height = Math.round(h * scale);
        const octx = off.getContext('2d');

        const offInk = document.createElement('canvas');
        offInk.width = off.width;
        offInk.height = off.height;
        const oinkCtx = offInk.getContext('2d');
        renderInkLayer(oinkCtx, w, h, scale, -1);

        octx.scale(scale, scale);
        paintPaperBackground(octx, c.paper, w, h);
        octx.setTransform(1, 0, 0, 1, 0, 0);
        octx.drawImage(offInk, 0, 0);
        try {
          const savedPath = await api.savePng(off.toDataURL('image/png'));
          if (savedPath) api.toast('已导出高清画作到：' + savedPath);
        } catch (err) {
          api.toast(err.message || '导出失败');
        }
      }

      function localPoint(e) {
        const rect = pad.getBoundingClientRect();
        const { w, h } = padSize();
        return {
          x: round1(((e.clientX - rect.left) / Math.max(1, rect.width)) * w),
          y: round1(((e.clientY - rect.top) / Math.max(1, rect.height)) * h)
        };
      }

      pad.ondblclick = e => {
        e.stopPropagation();
        const pt = localPoint(e);
        const hit = findTextAt(ctx, c.strokes, pt.x, pt.y);
        if (hit) {
          openTextEditor(hit.stroke.x, hit.stroke.y, hit.index);
        } else if (tool === 'text') {
          openTextEditor(pt.x, pt.y, -1);
        }
      };

      pad.onpointerdown = e => {
        if (e.button !== 0) return;
        e.stopPropagation();
        e.preventDefault();
        select(c);
        if (editingText) {
          commitTextEditor();
          if (tool === 'text') return;
        }
        root.focus({ preventScroll: true });
        const pt = localPoint(e);
        lastPt = pt;
        lastTs = performance.now();

        if (tool === 'text') {
          const hit = findTextAt(ctx, c.strokes, pt.x, pt.y);
          if (hit) {
            // Prepare to either drag-move this text box or click to edit it
            pointerId = e.pointerId;
            pad.setPointerCapture(e.pointerId);
            dragText = { index: hit.index, startPt: pt, origX: hit.stroke.x, origY: hit.stroke.y, moved: false };
            return;
          }
          openTextEditor(pt.x, pt.y, -1);
          return;
        }

        pointerId = e.pointerId;
        pad.setPointerCapture(e.pointerId);
        wrap.classList.add('is-drawing');

        if (tool === 'eraser') {
          hoverPt = pt;
          activeStroke = { tool: 'erase', size: currentBrush().erase, pts: [[pt.x, pt.y]] };
          redraw();
          return;
        }

        if (tool === 'pen' || tool === 'highlighter') {
          const pressure = e.pointerType === 'pen' && e.pressure > 0 ? clamp(0.45 + e.pressure * 0.9, 0.5, 1.35) : 1;
          activeStroke = { tool, color, size, pts: [[pt.x, pt.y, round1(pressure)]] };
        } else {
          activeStroke = { tool, color, size, x1: pt.x, y1: pt.y, x2: pt.x, y2: pt.y };
        }
        redraw();
      };

      pad.onpointermove = e => {
        const pt = localPoint(e);
        if (tool === 'eraser' && pointerId === null) {
          hoverPt = pt;
          redraw();
        }
        if (pointerId !== e.pointerId) return;
        e.stopPropagation();

        if (dragText) {
          const dx = pt.x - dragText.startPt.x, dy = pt.y - dragText.startPt.y;
          if (!dragText.moved && Math.hypot(dx, dy) > 4) {
            pushUndo();
            dragText.moved = true;
          }
          if (dragText.moved) {
            c.strokes[dragText.index].x = round1(dragText.origX + dx);
            c.strokes[dragText.index].y = round1(dragText.origY + dy);
            redraw();
          }
          return;
        }

        if (tool === 'eraser') {
          hoverPt = pt;
          if (!activeStroke) return;
          if (Math.hypot(pt.x - lastPt.x, pt.y - lastPt.y) < 1.8) return;
          activeStroke.pts.push([pt.x, pt.y]);
          lastPt = pt;
          redraw();
          return;
        }
        if (!activeStroke) return;

        if (tool === 'pen' || tool === 'highlighter') {
          const dist = Math.hypot(pt.x - lastPt.x, pt.y - lastPt.y);
          if (dist < 1.8) return;
          const now = performance.now();
          const dt = Math.max(4, now - lastTs);
          let weight = 1;
          if (e.pointerType === 'pen' && e.pressure > 0) {
            weight = clamp(0.45 + e.pressure * 0.95, 0.48, 1.38);
          } else {
            const speed = dist / dt;
            weight = clamp(1.16 - speed * 0.28, 0.62, 1.18);
          }
          const prevW = activeStroke.pts[activeStroke.pts.length - 1][2] ?? 1;
          weight = prevW * 0.65 + weight * 0.35;
          activeStroke.pts.push([pt.x, pt.y, round1(weight)]);
          lastPt = pt;
          lastTs = now;
        } else {
          let tx = pt.x, ty = pt.y;
          if (e.shiftKey) {
            const dx = tx - activeStroke.x1, dy = ty - activeStroke.y1;
            if (tool === 'arrow') {
              const step = Math.PI / 12;
              const ang = Math.round(Math.atan2(dy, dx) / step) * step;
              const len = Math.hypot(dx, dy);
              tx = round1(activeStroke.x1 + Math.cos(ang) * len);
              ty = round1(activeStroke.y1 + Math.sin(ang) * len);
            } else {
              const side = Math.max(Math.abs(dx), Math.abs(dy));
              tx = round1(activeStroke.x1 + Math.sign(dx || 1) * side);
              ty = round1(activeStroke.y1 + Math.sign(dy || 1) * side);
            }
          }
          activeStroke.x2 = tx;
          activeStroke.y2 = ty;
        }
        redraw();
      };

      pad.onpointerleave = () => {
        if (hoverPt) { hoverPt = null; redraw(); }
      };

      const finishStroke = e => {
        if (pointerId !== e.pointerId) return;
        pointerId = null;
        wrap.classList.remove('is-drawing');
        if (dragText) {
          const dt = dragText;
          dragText = null;
          if (dt.moved) save();
          else openTextEditor(dt.origX, dt.origY, dt.index);
          return;
        }
        if (activeStroke) {
          const valid =
            (activeStroke.pts && activeStroke.pts.length > 0) ||
            Math.hypot((activeStroke.x2 || 0) - (activeStroke.x1 || 0), (activeStroke.y2 || 0) - (activeStroke.y1 || 0)) > 2;
          if (valid) {
            pushUndo();
            c.strokes.push(activeStroke);
            save();
          }
          activeStroke = null;
          redraw();
        }
      };
      pad.onpointerup = pad.onpointercancel = pad.onlostpointercapture = finishStroke;

      buildSwatches();
      syncButtons();
      redraw();

      const ctrl = {
        card: c,
        resize: redraw,
        redraw,
        undo: undoStroke,
        redo: redoStroke,
        cyclePaper,
        clear: clearPaper,
        exportPng,
        setTool,
        setColor,
        setFullscreen,
        toggleFullscreen,
        isFullscreen: () => fullscreen,
        openText: (x, y) => openTextEditor(x, y, -1),
        addDemoStroke(stroke) { pushUndo(); c.strokes.push(stroke); redraw(); save(); }
      };
      sketchCtrls.set(c, ctrl);
    }

    function render(c) {
      const node = el(world, 'cyc-card cyc-' + c.type + (c.type === 'note' || c.type === 'sketch' ? '' : ' glass'));
      nodes.set(c, node);
      layout(c);
      if (c.type === 'note') {
        const head = el(node, 'cyc-head');
        head.innerHTML = svg('grip');
        head.title = '拖动便签';
        colors.forEach((label, index) => {
          const b = button(head, null, label, () => { colorize(c, index); save(); });
          b.classList.add('cyc-swatch');
          b.dataset.tone = index;
        });
        colorize(c, c.color);
        const area = el(node, 'cyc-text', 'textarea');
        area.placeholder = '写点什么…';
        area.setAttribute('aria-label', '便签内容');
        area.value = c.text;
        area.spellcheck = false;
        area.oninput = () => { c.text = area.value; save(); };
        area.onfocus = () => select(c);
      } else if (c.type === 'sketch') {
        mountSketch(c, node);
      } else {
        node.title = '双击打开 · ' + c.item.name;
        if (c.type === 'image') {
          const img = el(node, 'cyc-photo', 'img');
          img.alt = c.item.name;
          img.draggable = false;
          img.onerror = () => { img.remove(); el(node, 'cyc-missing', 'span', '找不到图片 · ' + c.item.name); };
          img.src = api.media(c.item.path);
        } else {
          el(node, 'cyc-icon').innerHTML = api.icon(c.item);
          const name = el(node, 'cyc-name');
          el(name, '', 'strong', c.item.name);
          el(name, '', 'span', { app:'应用程序', folder:'文件夹', game:'游戏', audio:'音频', video:'视频', doc:'文档' }[c.item.kind] || '文件');
        }
        const open = button(node, 'open', '打开', () => api.open(c.item));
        open.classList.add('cyc-open');
      }
      const more = button(node, 'more', '更多操作', () => {
        const r = more.getBoundingClientRect();
        cardMenu(c, r.left, r.bottom);
      });
      more.classList.add('cyc-more');
      const handle = el(node, 'cyc-resize');
      handle.title = '调整大小';
      handle.innerHTML = svg('resize');
      node.onpointerdown = e => {
        if (e.button !== 0) return;
        e.stopPropagation();
        if (connectMode) {
          if (!connectFrom) { setConnectMode(true, c); }
          else if (connectFrom === c) { setConnectMode(false); }
          else { addEdge(connectFrom, c); }
          return;
        }
        select(c);
        if (c.type === 'sketch') {
          if (sketchCtrls.get(c)?.isFullscreen()) return;
          if (e.target.closest('.cyc-resize')) beginDrag(e, c, true);
          else if (e.target.closest('.cyc-head') && !e.target.closest('button,input,label')) beginDrag(e, c, false);
          return;
        }
        if (!e.target.closest('button,textarea,input,label')) beginDrag(e, c, !!e.target.closest('.cyc-resize'));
      };
      node.ondblclick = e => {
        e.stopPropagation();
        if (c.type === 'sketch' || e.target.closest('button,textarea,.cyc-resize,canvas')) return;
        if (c.type === 'note') edit(c); else api.open(c.item);
      };
      node.oncontextmenu = e => { e.preventDefault(); e.stopPropagation(); cardMenu(c, e.clientX, e.clientY); };
    }
    function insert(c) {
      cards.push(c); render(c); select(c); save();
    }
    function target(w = 246, h = 178) {
      let x = v.x - w / 2, y = v.y - h / 2;
      for (let i = 0; i < 12 && cards.some(c => Math.abs(c.x-x)<20 && Math.abs(c.y-y)<20); i++) {
        x += 30; y += 38;
      }
      return {x,y};
    }
    function visibleTarget(p, h, w = 246) {
      const left = v.x + (20 - width()/2)/v.z, top = v.y + (76 - height()/2)/v.z;
      return {
        x:clamp(p.x, left, Math.max(left, v.x + (width()/2-20)/v.z - w)),
        y:clamp(p.y, top, Math.max(top, v.y + (height()/2-100)/v.z - h))
      };
    }
    function addNote(at = target()) {
      const p = visibleTarget(at, 178);
      const c = note(p.x, p.y, '', cards.length % colors.length);
      insert(c); edit(c);
    }
    function addSketch(at = target(500, 360), paper = 'blank') {
      const p = visibleTarget(at, 360, 500);
      const c = sketch(p.x, p.y, paper);
      insert(c);
      return c;
    }
    function addItems(items, clientX, clientY) {
      if (disposed || !items?.length) return;
      const columns = Math.max(1, Math.min(Math.ceil(Math.sqrt(items.length)), Math.floor((width()-48)/(260*v.z))));
      const step = items.some(i => i.kind === 'image') ? 196 : 96;
      const p = visibleTarget(clientX == null ? target() : point(clientX, clientY), step-16);
      items.forEach((item, i) => insert(link(item, p.x + (i%columns)*262, p.y + Math.floor(i/columns)*step)));
      if (items.length > 1) fit();
      api.loadIcons();
    }
    async function pick(type, x, y) {
      try { addItems(await api.pick(type), x, y); }
      catch (error) { api.toast(error.message || '无法添加文件'); }
    }
    async function pasteFromClipboard() {
      if (!api.pasteClipboard) return;
      try {
        const res = await api.pasteClipboard();
        if (!res || res.kind === 'empty') {
          api.toast('剪贴板为空，可先截屏或复制图片/文字后按 Ctrl + V');
          return;
        }
        if (res.kind === 'image' && res.item) {
          addItems([res.item]);
          api.toast('已粘贴剪贴板截图到画布');
        } else if (res.kind === 'files' && res.items?.length) {
          addItems(res.items);
          api.toast('已粘贴 ' + res.items.length + ' 个文件到画布');
        } else if (res.kind === 'text' && res.text) {
          const p = visibleTarget(target(), 178);
          insert(note(p.x, p.y, res.text, cards.length % colors.length));
          api.toast('已粘贴剪贴板文字为便签');
        }
      } catch (err) {
        api.toast(err.message || '粘贴剪贴板内容失败');
      }
    }
    function menu(x, y) {
      const entries = [
        ['新建画板（自由白纸）', () => addSketch(point(x,y))],
        ['新建便签', () => addNote(point(x,y))],
        ['粘贴剪贴板 (Ctrl + V)', () => pasteFromClipboard()],
        ['连线模式（连接卡片）', () => setConnectMode(!connectMode)],
        ['添加图片', () => pick('image',x,y)],
        ['添加文件', () => pick('files',x,y)], ['添加文件夹', () => pick('folder',x,y)],
        ['查看全部', fit]
      ];
      if (deleted.length) entries.push(['撤销移除', restore]);
      api.menu(x, y, entries);
    }
    button(bar, 'note', '新建便签', () => addNote());
    button(bar, 'sketch', '新建画板（自由手绘白纸）', () => addSketch());
    const connectBtn = button(bar, 'connect', '连线模式（点击两张卡片建立箭头连线）', () => setConnectMode(!connectMode));
    button(bar, 'image', '添加图片', () => pick('image'));
    button(bar, 'file', '添加文件', () => pick('files'));
    button(bar, 'folder', '添加文件夹', () => pick('folder'));
    el(bar, 'cyc-divider');
    button(bar, 'minus', '缩小', () => zoom(v.z/1.2));
    const percent = button(bar, null, '恢复 100% 缩放', () => zoom(1));
    percent.classList.add('cyc-percent');
    button(bar, 'plus', '放大', () => zoom(v.z*1.2));
    button(bar, 'fit', '查看全部', fit);
    bar.onpointerdown = bar.ondblclick = e => e.stopPropagation();
    bar.oncontextmenu = e => { e.preventDefault(); e.stopPropagation(); };

    function beginDrag(e, c, resize) {
      if (drag) return;
      e.preventDefault();
      root.focus({preventScroll:true});
      const node = c ? nodes.get(c) : root;
      drag = { id:e.pointerId, left:e.clientX, top:e.clientY, c, resize, node, original: {...(c || v)} };
      node.setPointerCapture(e.pointerId);
      node.classList.add('cyc-dragging');
    }
    root.onpointerdown = e => {
      if (e.button === 0 || e.button === 1) { select(null); beginDrag(e, null, false); }
    };
    root.onpointermove = e => {
      if (!drag || e.pointerId !== drag.id) return;
      const {c, left, top, resize, original} = drag;
      const dx = (e.clientX-left)/v.z, dy = (e.clientY-top)/v.z;
      if (!drag.moved && Math.hypot(dx,dy)*v.z < 3) return;
      drag.moved = true;
      if (!c) {
        v.x = original.x-dx; v.y = original.y-dy; paint();
      } else {
        if (resize) {
          const minW = c.type === 'sketch' ? 410 : c.type === 'note' ? 184 : 150;
          const minH = c.type === 'sketch' ? 230 : c.type === 'link' ? 68 : 114;
          c.w = clamp(original.w+dx, minW, 1600);
          c.h = clamp(original.h+dy, minH, 1200);
        } else { c.x = original.x+dx; c.y = original.y+dy; }
        layout(c);
      }
    };
    root.onpointerup = root.onpointercancel = root.onlostpointercapture = e => {
      if (!drag || e.pointerId !== drag.id) return;
      drag.node.classList.remove('cyc-dragging');
      if (drag.moved) save();
      drag = null;
    };
    root.onwheel = e => {
      e.stopPropagation();
      if (e.target.matches('textarea') && e.target.scrollHeight > e.target.clientHeight && !e.ctrlKey) return;
      e.preventDefault();
      if (!drag) zoom(v.z * Math.exp(-clamp(e.deltaY * (e.deltaMode ? 16 : 1),-240,240)*.0017), point(e.clientX,e.clientY));
    };
    root.oncontextmenu = e => { e.preventDefault(); e.stopPropagation(); select(null); menu(e.clientX,e.clientY); };
    root.onkeydown = e => {
      if (e.target.matches('textarea')) {
        e.stopPropagation();
        if (!e.isComposing && (e.key==='Escape' || (e.ctrlKey && e.key==='Enter'))) {
          e.preventDefault(); root.focus({preventScroll:true});
        }
        return;
      }
      if (drag || e.isComposing) return;
      const k = e.key.toLowerCase();
      if (e.ctrlKey && k === 'v') {
        e.preventDefault(); e.stopPropagation();
        pasteFromClipboard();
        return;
      }
      if (e.ctrlKey && k === 'z') {
        if (selected?.type === 'sketch' && sketchCtrls.get(selected)?.undo()) { e.preventDefault(); e.stopPropagation(); return; }
        if (deleted.length) { restore(); e.preventDefault(); e.stopPropagation(); return; }
        return;
      }
      if (e.ctrlKey && (k === 'y' || (e.shiftKey && k === 'z'))) {
        if (selected?.type === 'sketch' && sketchCtrls.get(selected)?.redo()) { e.preventDefault(); e.stopPropagation(); return; }
        return;
      }
      if (e.key==='Escape') {
        if (fsCtrl) { fsCtrl.setFullscreen(false); e.preventDefault(); e.stopPropagation(); return; }
        if (connectMode) { setConnectMode(false); e.preventDefault(); e.stopPropagation(); return; }
        if (selected) { select(null); e.preventDefault(); e.stopPropagation(); return; }
        return;
      }
      if (e.key==='Delete' && selected) remove(selected);
      else if (e.key==='Enter' && selected && e.target===root) {
        if (selected.type==='note') edit(selected);
        else if (selected.type!=='sketch') api.open(selected.item);
      }
      else if (e.key==='Home') fit();
      else if (e.ctrlKey && ['+','=','-','0'].includes(e.key)) zoom(e.key==='0'?1:e.key==='-'?v.z/1.2:v.z*1.2);
      else return;
      e.preventDefault(); e.stopPropagation();
    };
    const observer = new ResizeObserver(() => { paint(); fsCtrl?.redraw(); });
    observer.observe(root);
    cards.forEach(render); paint(); paintEdges(); api.loadIcons();
    requestAnimationFrame(() => { if (!disposed) root.focus({ preventScroll: true }); });
    return {
      addItems, addSketch, addEdge, pasteFromClipboard, menu,
      handleKey(e) { root.onkeydown(e); },
      getSketchCtrl(c) { return sketchCtrls.get(c); },
      destroy() {
        disposed = true; observer.disconnect(); clearTimeout(timer);
        root.remove(); api.save();
      }
    };
  };
})();
