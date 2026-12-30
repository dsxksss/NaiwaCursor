(() => {
  'use strict';
  const label = document.getElementById('github-downloads');
  const number = label.querySelector('strong');
  const key = 'NaiwaCursor:release-downloads:1';
  const endpoint = 'https://api.github.com/repos/dsxksss/NaiwaCursor/releases';

  function display({ count, time }) {
    number.textContent = count.toLocaleString('zh-CN');
    label.title = 'GitHub 正式版程序下载次数，不含国内站。更新于 ' + new Date(time).toLocaleString('zh-CN');
  }

  // Only cache completed totals. Rate limits or a failed later page must not
  // replace a valid count with zero or a partial sum.
  async function refresh() {
    try {
      const cached = JSON.parse(localStorage.getItem(key));
      if (cached && Number.isSafeInteger(cached.count) && cached.count >= 0 &&
          Number.isSafeInteger(cached.time) && cached.time > 0 && cached.time <= Date.now()) {
        display(cached);
        if (Date.now() - cached.time < 5 * 60 * 1000) return;
      }
    } catch { /* Storage is optional. */ }

    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 8000);
    try {
      const seen = new Set();
      let count = 0;
      for (let page = 1; ; page++) {
        const response = await fetch(endpoint + '?per_page=100&page=' + page, {
          signal: controller.signal, credentials: 'omit', referrerPolicy: 'no-referrer'
        });
        if (!response.ok) return;
        const releases = await response.json();
        if (!Array.isArray(releases)) return;
        for (const release of releases) {
          if (release.draft || release.prerelease) continue;
          for (const asset of release.assets) {
            if (asset.name !== 'NaiwaCursor.exe' || asset.state !== 'uploaded') continue;
            if (!Number.isSafeInteger(asset.id) || !Number.isSafeInteger(asset.download_count) ||
                asset.download_count < 0 || seen.has(asset.id)) return;
            seen.add(asset.id);
            count += asset.download_count;
          }
        }
        if (releases.length < 100) break;
      }
      if (!seen.size || !Number.isSafeInteger(count)) return;
      const result = { count, time: Date.now() };
      display(result);
      localStorage.setItem(key, JSON.stringify(result));
    } catch { /* Keep the last verified count if GitHub or storage is unavailable. */ }
    finally { clearTimeout(timer); }
  }
  refresh();
})();
