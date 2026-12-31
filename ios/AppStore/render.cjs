// Draws the pictures of the product page in the App Store from the screenshots of the workflow "iOS Store-Bilder".
// Needs Playwright with Chromium: node ios/AppStore/render.cjs <folder with iphone/ and ipad/> <target folder>
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const [source, target] = process.argv.slice(2);
if (!source || !target) throw new Error('Usage: node render.cjs <screenshots> <target>');

const root = path.join(__dirname, '../..');
const data = (file, type) => `data:${type};base64,${fs.readFileSync(file).toString('base64')}`;
const shot = (device, name) => data(path.join(source, device, `store-${name}.jpg`), 'image/jpeg');
const cover = name => data(path.join(root, 'ios/Bookly/DemoCovers', `demo-${name}.jpg`), 'image/jpeg');
const font = data(path.join(root, 'src/Bookly.Ui/wwwroot/fonts/manrope-latin-wght-normal.woff2'), 'font/woff2');

const base = `@font-face{font-family:Manrope;src:url(${font});font-weight:200 800}
  *{box-sizing:border-box;margin:0}body{font-family:Manrope;position:relative;overflow:hidden}
  h1{font-weight:700;letter-spacing:-.02em;line-height:1.12;text-align:center;text-wrap:balance}`;

// Every screenshot gets the colour of one book on the shelf of the app icon.
const screens = [
  { name: '1-bibliothek', text: 'Alle deine Bücher auf einen Blick', color: '#46587a' },
  { name: '2-buch', text: 'Merk dir, wie es war und wer es hat', color: '#54706a' },
  { name: '3-entdecken', text: 'Entdecke Bücher in deiner Nähe', color: '#7a3f43' },
  { name: '4-chat', text: 'Einfach fragen und ausborgen', color: '#2f3a4c' },
  { name: '5-statistik', text: 'Dein Lesejahr in Zahlen', color: '#8a6a35' },
];
const devices = {
  iphone: { width: 1206, height: 2622, only: screens.map(s => s.name), font: 104, top: 150, device: 1000, start: 520, border: 16, radius: 130 },
  ipad: { width: 2064, height: 2752, only: ['1-bibliothek', '2-buch', '5-statistik'], font: 168, top: 170, device: 1800, start: 700, border: 26, radius: 80 },
};

function screenshot(device, d, s) {
  return `<style>${base}body{background:${s.color}}
    h1{position:absolute;top:${d.top}px;left:90px;right:90px;font-size:${d.font}px;color:#fff}
    img{position:absolute;top:${d.start}px;left:${(d.width - d.device) / 2}px;width:${d.device}px;border:${d.border}px solid #14171b;border-radius:${d.radius}px;box-shadow:0 30px 90px rgb(0 0 0/.3)}
    </style><h1>${s.text}</h1><img src="${shot(device, s.name)}">`;
}

// The shelf of the app icon, with a gap where a lent book belongs.
function header(width, height) {
  const colors = ['#7a3f43', '#7f8d80', '#2f3a4c', '#a8803f', '#54706a', '#cdbfa5', '#4a5d80'];
  const heights = [690, 610, 720, 570, 660, 590, 700], widths = [150, 132, 160, 118, 144, 126, 154];
  const shelf = height - 190, gap = 210;
  const ink = c => (['#cdbfa5', '#7f8d80'].includes(c) ? '#2b3038' : '#f3efe6');
  const book = (x, w, h, c, i, lean = 0) => {
    const top = shelf - h, line = y => `<rect x="${x}" y="${y}" width="${w}" height="9" fill="${ink(c)}" opacity=".55"/>`;
    const deco = [
      [top + 60, top + 86, shelf - 96, shelf - 70].map(line).join(''),
      `<rect x="${x}" y="${shelf - 150}" width="${w}" height="76" fill="${ink(c)}" opacity=".32"/>`,
      `<rect x="${x + 26}" y="${top + 48}" width="${w - 52}" height="${h - 96}" rx="9" fill="none" stroke="${ink(c)}" stroke-width="9" opacity=".55"/>`,
    ][i % 3];
    return `<g${lean ? ` transform="rotate(${lean} ${lean < 0 ? x : x + w} ${shelf})"` : ''}><path fill="${c}" d="M${x} ${shelf}V${top + 14}q0-14 14-14H${x + w - 14}q14 0 14 14V${shelf}z"/>${deco}</g>`;
  };
  let left = '', right = '';
  for (let x = width / 2 - gap / 2, i = 0; x > -200; i++) { const w = widths[i % 7]; x -= w + 7; left += book(x, w, heights[i % 7], colors[i % 7], i); }
  for (let x = width / 2 + gap / 2, i = 3; x < width + 50; i++) { const w = widths[(i + 1) % 7]; right += book(x, w, heights[(i + 2) % 7], colors[(i + 1) % 7], i + 1); x += w + 7; }
  const cx = width / 2;
  return `<style>${base}body{background:#eceef1}svg{position:absolute;inset:0}
    h1{position:absolute;top:210px;left:0;right:0;font-size:164px;color:#2b3038}</style>
    <svg width="${width}" height="${height}">${left}${right}
      <rect x="${cx - 86}" y="${shelf - 640}" width="172" height="640" rx="14" fill="none" stroke="#9aa3ad" stroke-width="7" stroke-dasharray="26 20"/>
      <g transform="rotate(-90 ${cx} ${shelf - 320})"><text x="${cx}" y="${shelf - 292}" text-anchor="middle" font-family="Manrope" font-weight="700" font-size="84" fill="#7d5a26">bei Anna</text></g>
      <rect y="${shelf}" width="${width}" height="60" fill="#b9c1cb"/><rect y="${shelf + 60}" width="${width}" height="200" fill="#dcdfe4"/></svg>
    <h1>Wer hat mein Buch?</h1>`;
}

function search(width, height) {
  const books = [['bergkristall', 330, 1180, -7], ['alice-im-wunderland', 770, 860, -4], ['radetzkymarsch', width - 1310, 860, 4], ['schachnovelle', width - 870, 1180, 7]];
  return `<style>${base}body{background:#46587a}
    h1{position:absolute;top:170px;left:0;right:0;font-size:190px;color:#fff}
    .book{position:absolute;width:540px;border-radius:16px;box-shadow:0 30px 80px rgb(0 0 0/.35)}
    .phone{position:absolute;top:560px;left:${(width - 1080) / 2}px;width:1080px;border:18px solid #14171b;border-radius:140px;box-shadow:0 40px 120px rgb(0 0 0/.4)}
    </style>${books.map(([n, x, y, r]) => `<img class="book" src="${cover(n)}" style="left:${x}px;top:${y}px;transform:rotate(${r}deg)">`).join('')}
    <img class="phone" src="${shot('iphone', '1-bibliothek')}"><h1>Scannen, sammeln, verleihen</h1>`;
}

(async () => {
  const browser = await chromium.launch();
  const save = async (file, width, height, html) => {
    const page = await browser.newPage({ viewport: { width, height } });
    await page.setContent(html);
    await page.evaluate(() => Promise.all([document.fonts.ready, ...[...document.images].map(i => i.decode())]));
    fs.mkdirSync(path.dirname(path.join(target, file)), { recursive: true });
    await page.screenshot({ path: path.join(target, file), ...(file.endsWith('.jpg') && { type: 'jpeg', quality: 92 }) });
    await page.close();
  };
  // App Store Connect refuses a JPEG for the header.
  await save('kopfzeile.png', 3840, 1646, header(3840, 1646));
  await save('suchergebnisse.png', 3840, 2560, search(3840, 2560));
  for (const [device, d] of Object.entries(devices))
    for (const s of screens.filter(s => d.only.includes(s.name)))
      await save(`${device}/store-${s.name}.jpg`, d.width, d.height, screenshot(device, d, s));
  await browser.close();
})();
