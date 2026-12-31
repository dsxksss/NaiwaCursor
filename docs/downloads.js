(() => {
  'use strict';
  const label = document.getElementById('github-downloads');
  const number = label.querySelector('strong');
  // This is already the sum of both sources. Never add client-side GitHub
  // counts or reuse the old GitHub-only cache.
  const key = 'NaiwaCursor:exe-downloads:2';
  const endpoint = 'https://129.211.5.5:8753/naiwa/downloads.json';
  const format = t => new Date(t * 1000).toLocaleString('zh-CN', { timeZone: 'Asia/Shanghai' });
  let last = 0;

  function show(data) {
    if (!data || data.schema !== 1 || !Number.isSafeInteger(data.total) || data.total < 0 ||
        ![data.domesticSince, data.githubAt, data.updated].every(t => Number.isSafeInteger(t) && t > 0) ||
        data.updated > 8640000000000 || data.updated < Math.max(last, data.githubAt, data.domesticSince)) return false;
    last = data.updated;
    number.textContent = data.total.toLocaleString('zh-CN');
    label.title = 'GitHub 与国内站所有版本的 EXE 下载次数。国内站自 ' + format(data.domesticSince) +
      ' 起统计。更新于 ' + format(data.updated) + (data.updated - data.githubAt > 600 ?
        '，其中 GitHub 数据截至 ' + format(data.githubAt) : '') + '（北京时间）';
    return true;
  }

  async function refresh() {
    try {
      const cached = JSON.parse(localStorage.getItem(key));
      if (show(cached)) {
        const age = Date.now() - cached.updated * 1000;
        if (age >= 0 && age < 60000) return;
      }
    } catch { /* Private browsing may block local storage. */ }

    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 8000);
    try {
      const response = await fetch(endpoint, {
        signal: controller.signal, credentials: 'omit', referrerPolicy: 'no-referrer'
      });
      if (!response.ok) return;
      const data = await response.json();
      if (show(data)) localStorage.setItem(key, JSON.stringify(data));
    } catch { /* Keep the last full total or the dated snapshot in the HTML. */ }
    finally { clearTimeout(timer); }
  }
  refresh();
})();
