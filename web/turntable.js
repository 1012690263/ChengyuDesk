(() => {
  'use strict';
  const tracks = new WeakMap();
  const bound = new WeakSet();
  let smtcState = { active: false, selected: 'auto', sessions: [] };
  let sourceMode = 'auto'; // 'auto' | 'local' | <sessionId>

  const recordArt = `
    <span class="tt-disc" aria-hidden="true">
      <svg class="tt-label" viewBox="0 0 100 100">
        <defs>
          <linearGradient id="tt-sunset" x2="0" y2="1">
            <stop stop-color="#ce4364"/><stop offset=".38" stop-color="#ff9c9d"/>
            <stop offset=".64" stop-color="#ffdab6"/><stop offset="1" stop-color="#f57f86"/>
          </linearGradient>
        </defs>
        <path fill="url(#tt-sunset)" d="M0 0h100v100H0z"/>
        <circle cx="65" cy="34" r="15" fill="#fff4d7"/>
        <path fill="#ed657c" d="M0 41l12 2 10-8 20 13 10-4 18 12 30-19v32H0z"/>
        <path fill="#a03965" d="M0 33l16 14 9-2 13 12 14 5 16-5 17-12 15 4v21H0z"/>
        <path fill="#681e49" d="M0 57l9-3 16 7 21 2 26-1 18-7 10 1v11H0z"/>
        <path fill="#dc5570" d="M0 66h100v34H0z"/>
        <path fill="none" stroke="#ffd7b7" stroke-width="2.2" d="M34 68h45m-32 4h42m-37 5h21m-14 5h18M25 77h11m7 7h16m9 6h11"/>
        <path fill="none" stroke="#8c3153" stroke-width="2" d="m24 24 5 3 5-4m3-8 4 3 4-3"/>
      </svg>
      <img class="tt-cover" alt="" hidden>
    </span>
    <span class="tt-pin" aria-hidden="true"></span>
    <svg class="tt-arm" viewBox="0 0 120 120" aria-hidden="true">
      <defs>
        <linearGradient id="tt-steel" x1="0" y1="0" x2="1" y2=".18">
          <stop stop-color="#69707a"/><stop offset=".28" stop-color="#f9fcff"/>
          <stop offset=".56" stop-color="#c2c9d4"/><stop offset=".88" stop-color="#818995"/>
          <stop offset="1" stop-color="#e0e7f0"/>
        </linearGradient>
      </defs>
      <circle cx="111" cy="13" r="9.7" fill="#11141b" stroke="#565964" stroke-width=".8"/>
      <g class="tt-needle">
        <path d="M112 3v41q0 10-6 16L91 75" fill="none" stroke="#242830" stroke-width="6"/>
        <path d="M111 3v41q0 10-6 16L90 75" fill="none" stroke="#a4acba" stroke-width="4"/>
        <path d="M110 3v41q0 10-6 16L89 75" fill="none" stroke="#f6f8ff" stroke-width="1.7"/>
        <rect x="106.4" y="-1.5" width="9.2" height="8" rx="1.4" fill="url(#tt-steel)"/>
        <g transform="translate(93 72) rotate(45)">
          <rect x="-4.8" y="-8" width="9.6" height="18" rx="2" fill="#282c35" stroke="#16171d"/>
          <rect x="-4" y="-8" width="8" height="12" rx="1.6" fill="url(#tt-steel)"/>
          <rect x="-3.5" y="6" width="6.8" height="4.3" rx=".8" fill="#ff93a9"/>
          <path d="M-2 1h4" stroke="#363e4e" stroke-width="1.7"/>
        </g>
      </g>
      <circle cx="111" cy="13" r="7.8" fill="url(#tt-steel)" stroke="#161c23" stroke-width=".9"/>
      <circle cx="111" cy="13" r="4.7" fill="#565b67" stroke="#e0e8f3" stroke-width=".7"/>
      <circle cx="111" cy="13" r="2.5" fill="url(#tt-steel)"/>
    </svg>`;

  const formatTime = value => {
    const seconds = Math.max(0, Math.floor(Number.isFinite(value) ? value : 0));
    return Math.floor(seconds / 60) + ':' + String(seconds % 60).padStart(2, '0');
  };

  function isSmtcMode(audio) {
    if (sourceMode === 'local') return false;
    if (!smtcState || !smtcState.active) return false;
    if (audio && !audio.paused) return false;
    return true;
  }

  function updateTime(audio) {
    const player = document.querySelector('.turntable');
    if (!player || isSmtcMode(audio)) return;
    const counter = player.querySelector('.tt-time');
    const label = formatTime(audio.currentTime) + ' / ' + formatTime(audio.duration);
    if (counter.textContent !== label) {
      counter.textContent = label;
      player.querySelector('.track').setAttribute('aria-valuetext', label);
      const fraction = audio.duration > 0 ? Math.min(1, audio.currentTime / audio.duration) : 0;
      player.querySelector('.tt-needle').style.setProperty('--tt-angle', (1 + 7 * fraction).toFixed(2) + 'deg');
    }
  }

  function openSourcePicker(btn, audio) {
    if (typeof menu !== 'function') return;
    const r = btn.getBoundingClientRect();
    const sessions = Array.isArray(smtcState.sessions) ? smtcState.sessions : [];
    const pickSource = async id => {
      sourceMode = id;
      if (id !== 'local' && audio && !audio.paused) audio.pause();
      if (typeof call === 'function') {
        try {
          const data = await call('smtcSelect', id);
          window.updateSmtc(audio, data);
        } catch { renderPlayer(audio); }
      } else {
        renderPlayer(audio);
      }
      if (typeof toast === 'function') {
        const chosen = sessions.find(s => s.id === id);
        toast(id === 'local' ? '已切换为本地音乐模式' : id === 'auto' ? '已切换为自动跟随当前播放' : '已绑定音源：' + (chosen?.appName || id));
      }
    };

    const entries = [
      [(sourceMode === 'auto' ? '✓ ' : '') + '自动跟随当前播放', () => pickSource('auto'), 'music']
    ];
    if (sessions.length) {
      entries.push('-');
      sessions.forEach(s => {
        const mark = sourceMode === s.id ? '✓ ' : (s.playing ? '▶ ' : '○ ');
        const sub = s.title ? ' · ' + s.title.slice(0, 14) : '';
        entries.push([mark + (s.appName || '媒体') + sub, () => pickSource(s.id)]);
      });
    } else {
      entries.push(['（当前未检测到播放中的音乐或浏览器）', () => {}, 'music']);
    }
    entries.push('-');
    entries.push([(sourceMode === 'local' ? '✓ ' : '') + '本地音乐文件模式', () => pickSource('local'), 'folder']);
    entries.push(['添加本地音乐文件…', () => { sourceMode = 'local'; if (typeof call === 'function') call('smtcSelect', 'local').catch(() => {}); if (typeof addMusic === 'function') addMusic(true); }, 'plus']);
    menu(r.left - 40, Math.max(12, r.top - 160), entries);
  }

  function renderPlayer(audio) {
    const player = document.querySelector('.turntable');
    if (!player) return;
    const item = tracks.get(audio);
    const smtc = isSmtcMode(audio);
    const title = player.querySelector('.songName');
    const cover = player.querySelector('.tt-cover');
    const labelSvg = player.querySelector('.tt-label');
    const metaArtist = player.querySelector('.tt-artist');
    const srcPill = player.querySelector('.tt-src');
    const playBtn = player.querySelector('.play');
    const bar = player.querySelector('.track');

    player.classList.toggle('tt-smtc', smtc);
    if (srcPill) {
      srcPill.hidden = false;
      const sessionsCount = Array.isArray(smtcState.sessions) ? smtcState.sessions.length : 0;
      if (smtc) {
        srcPill.textContent = (smtcState.appName || '系统媒体') + ' ▾';
      } else if (sourceMode === 'local') {
        srcPill.textContent = '本地音乐 ▾';
      } else {
        srcPill.textContent = sessionsCount ? `音源(${sessionsCount}) ▾` : '切换音源 ▾';
      }
      srcPill.title = '点击选择接管的音乐软件、浏览器或本地音乐';
    }

    if (smtc) {
      player.classList.remove('tt-empty');
      player.classList.toggle('playing', !!smtcState.playing);
      title.textContent = smtcState.title || '正在播放';
      title.title = [smtcState.title, smtcState.artist, smtcState.appName].filter(Boolean).join(' · ');
      if (metaArtist) {
        metaArtist.textContent = smtcState.artist || smtcState.album || smtcState.appName || '系统媒体';
        metaArtist.hidden = false;
      }
      if (cover && labelSvg) {
        if (smtcState.art) {
          if (cover.src !== smtcState.art) cover.src = smtcState.art;
          cover.hidden = false;
          labelSvg.style.opacity = '0';
        } else {
          cover.hidden = true;
          labelSvg.style.opacity = '1';
        }
      }
      if (typeof svg === 'function') playBtn.innerHTML = svg(smtcState.playing ? 'pause' : 'play');
      playBtn.title = smtcState.playing ? '暂停播放' : '继续播放';
      const frac = smtcState.duration > 0 ? Math.min(1, Math.max(0, smtcState.position / smtcState.duration)) : 0;
      bar.disabled = true;
      bar.value = Math.round(frac * 1000);
      bar.style.setProperty('--played', (frac * 100).toFixed(1) + '%');
      player.querySelector('.tt-needle').style.setProperty('--tt-angle', (1 + 7 * frac).toFixed(2) + 'deg');
      return;
    }

    if (cover && labelSvg) {
      cover.hidden = true;
      labelSvg.style.opacity = '1';
    }
    if (metaArtist) metaArtist.hidden = true;
    title.textContent = item ? item.name.replace(/\.[^.]+$/, '') : '本地音乐';
    title.title = item?.name || '点击选择音乐文件';
    player.classList.toggle('tt-empty', !item);
    player.classList.toggle('playing', !audio.paused);
    if (typeof svg === 'function') playBtn.innerHTML = svg(audio.paused ? 'play' : 'pause');
    playBtn.title = !item ? '选择音乐并播放' : audio.paused ? '播放' : '暂停';
    bar.disabled = !item;
    updateTime(audio);
  }

  window.turntableSmtcActive = audio => isSmtcMode(audio);

  window.updateSmtc = (audio, data) => {
    smtcState = data ? data : { active: false, selected: sourceMode, sessions: [] };
    renderPlayer(audio);
  };

  window.paintTurntable = (audio, item) => {
    tracks.set(audio, item);
    renderPlayer(audio);
  };

  window.enhancePlayer = (player, audio) => {
    if (!player || player.classList.contains('turntable')) return;
    player.classList.add('turntable');
    const record = player.querySelector('.record');
    record.innerHTML = recordArt;
    player.querySelector('.song').insertAdjacentHTML('afterend', `
      <div class="tt-meta">
        <button class="tt-add" title="选择本地音乐" aria-label="选择本地音乐">
          <svg width="14" height="14" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" aria-hidden="true">
            <path d="M2.5 8h11M8 2.5v11"/>
          </svg><span>添加歌曲</span>
        </button>
        <span class="tt-artist" hidden></span>
        <span class="tt-time"></span>
        <button class="tt-src" type="button">切换音源 ▾</button>
      </div>`);
    player.querySelector('.tt-add').addEventListener('click', () => { sourceMode = 'local'; if (typeof addMusic === 'function') addMusic(true); });
    player.querySelector('.tt-src').addEventListener('click', e => {
      e.stopPropagation();
      openSourcePicker(e.currentTarget, audio);
    });
    if (!bound.has(audio)) {
      bound.add(audio);
      for (const event of ['timeupdate', 'durationchange', 'loadedmetadata', 'emptied'])
        audio.addEventListener(event, () => updateTime(audio));
    }
    renderPlayer(audio);
  };
})();
