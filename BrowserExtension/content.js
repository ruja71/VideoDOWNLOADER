const LOCAL_SERVER = 'http://localhost:9876';

function findVideoUrls() {
  const urls = new Set();

  // <video> elements with src or <source> children
  document.querySelectorAll('video').forEach(v => {
    if (v.src && v.src.startsWith('http')) urls.add(v.src);
    v.querySelectorAll('source').forEach(s => {
      if (s.src && s.src.startsWith('http')) urls.add(s.src);
    });
  });

  // <a> links pointing to video files
  document.querySelectorAll('a[href]').forEach(a => {
    const href = a.href;
    if (/\.(mp4|mkv|webm|avi|mov|flv|wmv|mp3|aac|m4a)(\?.*)?$/i.test(href)) {
      urls.add(href);
    }
  });

  // Open Graph video meta
  document.querySelectorAll('meta[property="og:video"]').forEach(m => {
    const content = m.getAttribute('content');
    if (content) urls.add(content);
  });

  return Array.from(urls);
}

function addDownloadButtons() {
  const videoUrls = findVideoUrls();
  if (videoUrls.length === 0) return;

  videoUrls.forEach(url => {
    // Try placing button near <video> elements
    document.querySelectorAll('video').forEach(video => {
      if (video.src === url || video.querySelector(`source[src="${url}"]`)) {
        addButtonToContainer(video.parentElement, url);
      }
    });

    // For direct links, add to page body
    if (document.querySelectorAll('video').length === 0) {
      addFloatingButton(url);
    }
  });
}

function addButtonToContainer(container, url) {
  if (container.querySelector('.vd-btn')) return;

  const bar = document.createElement('div');
  bar.className = 'vd-btn';
  bar.style.cssText = 'display:flex;gap:6px;margin:8px 0;';

  const videoBtn = createButton('Download Video', url, false);
  const audioBtn = createButton('Download Audio', url, true);

  bar.appendChild(videoBtn);
  bar.appendChild(audioBtn);
  container.prepend(bar);
}

function addFloatingButton(url) {
  if (document.querySelector('.vd-float-btn')) return;

  const btn = document.createElement('div');
  btn.className = 'vd-float-btn';
  btn.style.cssText = `
    position:fixed;bottom:20px;right:20px;z-index:99999;
    display:flex;flex-direction:column;gap:4px;
  `;

  const videoBtn = createButton('⬇ Video', url, false);
  const audioBtn = createButton('🎵 Audio', url, true);

  btn.appendChild(videoBtn);
  btn.appendChild(audioBtn);
  document.body.appendChild(btn);
}

function createButton(text, url, audio) {
  const btn = document.createElement('button');
  btn.textContent = text;
  btn.style.cssText = `
    padding:8px 16px;background:#2563EB;color:white;
    border:none;border-radius:6px;cursor:pointer;
    font-size:13px;font-weight:600;
    box-shadow:0 2px 8px rgba(37,99,235,0.3);
  `;
  btn.addEventListener('mouseenter', () => btn.style.background = '#1D4ED8');
  btn.addEventListener('mouseleave', () => btn.style.background = '#2563EB');

  btn.addEventListener('click', async () => {
    btn.textContent = 'Sending...';
    btn.disabled = true;

    try {
      const resp = await fetch(
        `${LOCAL_SERVER}/download?url=${encodeURIComponent(url)}&audio=${audio ? '1' : '0'}`
      );
      const data = await resp.json();
      btn.textContent = data.success ? '✓ Sent!' : '✗ Failed';
      setTimeout(() => { btn.textContent = text; btn.disabled = false; }, 2000);
    } catch {
      btn.textContent = '✗ App not running';
      setTimeout(() => { btn.textContent = text; btn.disabled = false; }, 3000);
    }
  });

  return btn;
}

// Wait for page load then add buttons
if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', addDownloadButtons);
} else {
  addDownloadButtons();
}
