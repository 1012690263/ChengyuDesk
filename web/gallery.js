(() => {
  'use strict';

  // Build ordered landscape artwork candidates: custom hero -> Steam library_hero -> custom cover.
  function landscapes(item) {
    const list = [];
    if (item.hero) list.push(item.hero);
    if (/^steam:\/\/rungameid\/\d+$/.test(item.path) && item.cover) {
      const match = item.cover.match(/^(.*[\\/]appcache[\\/]librarycache[\\/](?:\d+[\\/]|\d+_))library_(?:600x900|capsule)(_[a-z_-]+)?\.jpe?g$/i);
      if (match) {
        const base = match[1] + 'library_hero';
        list.push(base + (match[2] || '') + '.jpg', base + '.jpg');
      }
    }
    if (item.cover) list.push(item.cover);
    return [...new Set(list)];
  }

  window.polishGallery = (stage, arr) => {
    const shelf = stage.querySelector('.gameSpace');
    if (!shelf) return;
    shelf.classList.remove('glass');
    shelf.classList.add('gallery-wall');
    shelf.classList.toggle('gallery-empty', !arr.length);
    shelf.classList.toggle('gallery-solo', arr.length === 1);
    if (arr.length >= 3 && arr.length <= 6) {
      shelf.classList.add('gallery-row');
      shelf.style.setProperty('--posters', arr.length);
    }
    if (typeof state !== 'undefined' && state?.prefs?.animate === false) shelf.classList.add('gallery-still');
    if (typeof window.clock === 'function' && (typeof state === 'undefined' || state?.prefs?.clock !== false)) {
      const time = document.createElement('aside');
      time.className = 'clock glass gallery-time';
      stage.appendChild(time);
      window.clock();
    }

    const posters = [...shelf.querySelectorAll('[data-g]')];
    if (!posters.length) return;
    const strip = document.createElement('div');
    strip.className = 'gallery-strip';
    const scenes = new Map();
    let highlighted;
    const highlight = poster => {
      highlighted = poster;
      if (!scenes.has(poster)) return;
      for (const [card, scene] of scenes) scene.classList.toggle('spotlight', card === poster);
    };
    const reveal = () => {
      if (!scenes.size) return;
      if (!strip.isConnected) shelf.appendChild(strip);
      const first = posters.find(p => scenes.has(p));
      const chosen = scenes.has(highlighted) ? highlighted : first;
      for (const [card, scene] of scenes) scene.classList.toggle('spotlight', card === chosen);
    };
    let candidates = 0;
    posters.forEach((poster, index) => {
      const item = arr[index];
      const photo = poster.querySelector(':scope > img');
      if (photo) { photo.alt = ''; photo.decoding = 'async'; }
      poster.setAttribute('aria-label', item.name);
      const choices = landscapes(item);
      if (++candidates > 8) return;
      const scene = document.createElement('button');
      scene.type = 'button';
      scene.className = 'gallery-scene';
      scene.dataset.scene = String(index);
      scene.style.order = index;
      scene.title = item.name + '（右键或拖图可更换底部横图）';
      scene.setAttribute('aria-label', item.name);
      const caption = document.createElement('span');
      caption.textContent = item.name;
      const play = document.createElement('i');
      play.setAttribute('aria-hidden', 'true');
      // Keep startup behaviour and context actions synchronized with the original card.
      scene.onclick = e => poster.onclick?.(e);
      scene.ondblclick = e => poster.ondblclick?.(e);
      scene.oncontextmenu = e => poster.oncontextmenu?.(e);
      for (const element of [scene, poster]) {
        element.addEventListener('mouseenter', () => highlight(poster));
        element.addEventListener('focus', () => highlight(poster));
      }
      const mountScene = () => {
        if (!scenes.has(poster)) {
          scenes.set(poster, scene);
          strip.appendChild(scene);
          reveal();
          if (poster.matches(':hover,:focus-visible')) highlight(poster);
          window.prismEngine?.refresh();
        }
      };
      if (choices.length) {
        const art = new Image();
        art.alt = '';
        art.draggable = false;
        scene.append(art, caption, play);
        mountScene();
        art.onerror = () => {
          if (choices.length) {
            art.src = media(choices.shift());
          } else {
            art.remove();
            scene.classList.add('no-art');
            if (typeof icon === 'function') scene.insertAdjacentHTML('afterbegin', icon(item));
            if (typeof loadIcons === 'function') loadIcons();
          }
        };
        art.src = media(choices.shift());
      } else {
        scene.classList.add('no-art');
        if (typeof icon === 'function') scene.insertAdjacentHTML('afterbegin', icon(item));
        scene.append(caption, play);
        mountScene();
      }
    });
    window.prismEngine?.refresh();
  };
})();
