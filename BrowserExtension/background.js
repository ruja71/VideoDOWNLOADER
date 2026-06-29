const LOCAL_SERVER = 'http://localhost:9876';

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (message.action === 'download' || message.action === 'downloadAudio') {
    const audio = message.action === 'downloadAudio';
    const url = message.url;

    fetch(`${LOCAL_SERVER}/download?url=${encodeURIComponent(url)}&audio=${audio ? '1' : '0'}`)
      .then(r => r.json())
      .then(data => sendResponse({ success: data.success }))
      .catch(() => sendResponse({ success: false }));

    return true; // keep channel open for async response
  }
});
