'use strict';
// Independent playback of WE's current selection; no desktop screen capture.
const target = document.getElementById('wallpaper');
const status = document.getElementById('status');
let scene = null, video = null, current = '', busy = false, paused = false;
let generation = 0, rendererTask = null, stateError = '';
function ready(value) {
  target.style.visibility = value ? 'visible' : 'hidden';
  if (window.chrome?.webview) window.chrome.webview.postMessage({ kind: 'wallpaper-ready', ready: value });
}
function renderer() {
  if (!rendererTask) rendererTask = new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = 'webwallgl.global.min.js';
    script.onload = () => resolve(window.WebWallGL);
    script.onerror = () => { rendererTask = null; script.remove(); reject(new Error('场景播放器加载失败')); };
    document.head.append(script);
  });
  return rendererTask;
}
function report(text, error = false) {
  status.textContent = text || '';
  if (window.chrome?.webview) window.chrome.webview.postMessage({ kind: 'wallpaper-status', text: text || 'playing', current, error });
}
function reportStateError(text) {
  if (text !== stateError) report(text, true);
  stateError = text;
}
function release() {
  ++generation;
  ready(false);
  if (scene) { scene.destroy(); scene = null; }
  if (video) { video.pause(); video.removeAttribute('src'); video.load(); video.remove(); video = null; }
  target.replaceChildren();
}
window.wallpaperControl = {
  opacity(value) { target.style.opacity = Math.max(0, Math.min(1, Number(value) || 0)); },
  pause(value) {
    paused = !!value;
    if (scene) paused ? scene.pause() : scene.resume();
    if (video) paused ? video.pause() : video.play().catch(() => {});
  },
  diagnostics() { return { current, paused, scene: scene?.stats || null, video: video ? { time: video.currentTime, ready: video.readyState, paused: video.paused } : null, error: status.textContent }; }
};
async function refresh() {
  if (busy || (document.hidden && !window.claudiaKeepAlive) || paused) return;
  busy = true;
  try {
    const requestVersion = generation;
    let selected;
    try {
      const response = await fetch('state', { cache: 'no-store', headers: { 'X-ClaudiaIDE': '1' } });
      if (!response.ok) throw new Error('HTTP ' + response.status);
      selected = await response.json();
      if (typeof selected?.id !== 'string') throw new Error('状态数据无效');
    } catch (error) {
      // A failed poll says nothing about the wallpaper already playing.
      if (requestVersion === generation) reportStateError('壁纸状态读取失败：' + (error.message || String(error)));
      return;
    }
    if (requestVersion !== generation) return;
    if (!selected.id) {
      if (current) { release(); current = ''; }
      reportStateError(selected.error || '当前未选择壁纸');
      return;
    }
    if (stateError && selected.id === current && status.textContent === stateError) report('');
    stateError = '';
    if (selected.id === current) return;
    release(); current = selected.id;
    const version = generation;
    const firstFrame = () => { if (version === generation) { ready(true); report(''); } };
    report('正在加载：' + selected.title);
    if (selected.type === 'video') {
      video = document.createElement('video');
      video.muted = true; video.loop = true; video.autoplay = true; video.playsInline = true;
      video.src = selected.source + selected.entry.split('/').map(encodeURIComponent).join('/');
      const playingVideo = video;
      // WebView2 may pause muted video itself after a tab becomes hidden.
      // Keep retained editor players advancing, but never revive a released clip.
      video.addEventListener('pause', () => {
        if (window.claudiaKeepAlive && document.hidden && !paused && version === generation)
          playingVideo.play().catch(() => {});
      });
      video.addEventListener('playing', () => {
        if (version !== generation) return;
        if (playingVideo.requestVideoFrameCallback) playingVideo.requestVideoFrameCallback(firstFrame);
        else requestAnimationFrame(() => requestAnimationFrame(firstFrame));
      });
      video.addEventListener('error', () => { if (version === generation) { ready(false); report('此视频无法播放。请先确认它在 Wallpaper Engine 中正常播放，或更换 MP4 视频；打开启用窗口可查看日志和教程。', true); } });
      target.append(video); await video.play();
    } else {
      const engine = await renderer();
      if (version !== generation) return;
      scene = engine.createScene(target, {
        fit: 'cover', fps: 30, volume: 0,
        // WebWallGL onReady runs after its first rendered frame.
        onReady: firstFrame,
        onError: error => { if (version === generation) { ready(false); report('场景渲染失败，请更换壁纸或尝试视频壁纸。详细原因：' + String(error?.message || error).slice(0, 200), true); } }
      });
      await scene.load(engine.httpSource(selected.source));
    }
    if (paused) window.wallpaperControl.pause(true);
  } catch (error) { release(); report('壁纸加载失败。请重新检测，或更换视频壁纸。详细原因：' + (error.message || String(error)), true); current = ''; }
  finally { busy = false; }
}
document.addEventListener('visibilitychange', () => {
  if (document.hidden) { if (!window.claudiaKeepAlive) { if (scene) scene.pause(); if (video) video.pause(); } }
  else { window.wallpaperControl.pause(paused); refresh(); }
});
window.addEventListener('pagehide', release);
setInterval(refresh, 2000);
refresh();
