// The page list's icons (skin/outlier/assets/olr-nav-*.png), drawn on a 16 x 16 grid as white lines; navigation.uss tints them.
// 48 px each: twice what 16 units take on a 3440 screen. The owner chose the drawing on 23 Dec 2026 ("With icons").
//   node tools/nav-icons/make.js        (needs Playwright)
const { chromium } = require('playwright'), path = require('path');
const ICONS = {
  home: '<path d="M2.5 7.5L8 2.5l5.5 5M4 6.5v7h8v-7M6.7 13.5V9.8h2.6v3.7"/>',
  messages: '<rect x="2" y="3.5" width="12" height="9" rx="1.2"/><path d="M2.5 4.5L8 8.8l5.5-4.3"/>',
  fixtures: '<rect x="2.2" y="3.2" width="11.6" height="10.3" rx="1.2"/><path d="M2.2 6.5h11.6M5.3 1.8v2.6M10.7 1.8v2.6"/>',
  competitions: '<path d="M4.8 2.5h6.4v4a3.2 3.2 0 01-6.4 0zM4.8 3.7H2.5c0 2.3.9 3.5 2.6 3.7M11.2 3.7h2.3c0 2.3-.9 3.5-2.6 3.7M8 9.7v3.6M5.3 13.5h5.4"/>',
  news: '<path d="M2.2 3h9.3v9a1.4 1.4 0 001.4 1.4H3.6A1.4 1.4 0 012.2 12zM11.5 6h2.3v6a1.2 1.2 0 01-1.2 1.4M4.6 5.6h4.6M4.6 8h4.6M4.6 10.4h3"/>',
  squad: '<path d="M5.6 2.6L2 4.6l1.2 3 1.4-.6v6.4h6.8V7l1.4.6 1.2-3-3.6-2c-.5 1.1-1.3 1.7-2.4 1.7S6.1 3.7 5.6 2.6z"/>',
  tactics: '<rect x="2.2" y="2.5" width="11.6" height="11" rx="1.2"/><circle cx="5.5" cy="10.3" r="1.3"/><path d="M7 9.2c2.5-.5 3.5-1.7 3.6-4M9 6.3l1.6-1.6 1.5 1.6"/>',
  training: '<path d="M6.9 2.5h2.2l2.9 9H4zM2.2 13.5h11.6M5.9 5.7h4.2M5 8.6h6"/>',
  datahub: '<path d="M2.5 13.5h11M4.3 11V8.2M7.2 11V4.8M10 11V6.7M12.6 11V2.8"/>',
  youth: '<path d="M8 13.5V7.5M8 9.5c0-2.7-1.6-4.2-4.8-4.2 0 2.9 1.6 4.3 4.8 4.2zM8 7.5c0-2.9 1.7-4.7 5-4.8 0 3.2-1.7 4.9-5 4.8z"/>',
  targets: '<circle cx="8" cy="8" r="5.7"/><circle cx="8" cy="8" r="2.5"/><path d="M8 1v2.6M8 12.4V15M1 8h2.6M12.4 8H15"/>',
  players: '<ellipse cx="8" cy="4" rx="5.2" ry="1.9"/><path d="M2.8 4v8c0 1 2.3 1.9 5.2 1.9s5.2-.9 5.2-1.9V4M2.8 8c0 1 2.3 1.9 5.2 1.9S13.2 9 13.2 8"/>',
  scouting: '<circle cx="7" cy="7" r="4.5"/><path d="M10.3 10.3l3.5 3.5"/>',
  planner: '<rect x="3" y="3" width="10" height="11" rx="1.2"/><path d="M5.8 1.9h4.4v2.3H5.8zM5.3 7.3h5.4M5.3 9.7h5.4M5.3 12h3"/>',
  deals: '<path d="M2.5 5.5h10.2M10 2.7l2.8 2.8L10 8.3M13.5 10.7H3.3M6 7.9l-2.8 2.8L6 13.5"/>',
  club: '<path d="M8 1.9l5.3 1.7v4.2c0 3-2 5.2-5.3 6.4C4.7 13 2.7 10.8 2.7 7.8V3.6zM8 1.9v12.3"/>',
  finances: '<rect x="1.8" y="4" width="12.4" height="8" rx="1.2"/><circle cx="8" cy="8" r="1.9"/><path d="M4 8h.1M12 8h.1"/>',
  staff: '<circle cx="6" cy="5.2" r="2.4"/><path d="M1.8 13.3c0-2.7 1.6-4.2 4.2-4.2s4.2 1.5 4.2 4.2M10.3 3a2.4 2.4 0 010 4.5M11.8 9.5c1.5.6 2.4 1.9 2.4 3.8"/>',
  bookmarks: '<path d="M4.2 2.2h7.6v11.6L8 10.9l-3.8 2.9z"/>',       // 16:9 only: the bookmarks in the strip of icons
  career: '<rect x="2" y="5" width="12" height="8.5" rx="1.2"/><path d="M5.7 5V2.9h4.6V5M2 8.7h12M8 7.9v1.7"/>',
};
(async () => {
  const b = await chromium.launch(), p = await b.newPage({ viewport: { width: 48, height: 48 } });
  for (const [name, d] of Object.entries(ICONS)) {
    await p.setContent(`<body style="margin:0"><svg style="display:block" width="48" height="48" viewBox="0 0 16 16" fill="none" stroke="#fff" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`);
    await p.screenshot({ path: path.join(__dirname, `../../skin/${name === 'bookmarks' ? 'variants/16x9' : 'outlier'}/assets/olr-nav-${name}.png`), omitBackground: true });
  }
  await b.close();
})();
