// Draws the app icon: the bookshelf of the login page (src/Bookly.Ui/Security/OwnLogin/LoginShelf.cs) without titles.
// Writes the three variants iOS asks for into the asset catalog. Needs Playwright with Chromium: node ios/AppIcon/render.cjs
const { chromium } = require('playwright');
const path = require('path');

const target = path.join(__dirname, '../Bookly/Assets.xcassets/AppIcon.appiconset');
const shelfTop = 812;

// The leaning book is the "Bookly" of the login page, the outer books run off the icon like the shelf does there.
const books = [
  { x: -40, width: 128, height: 500, color: '#cdbfa5', tint: 200, band: 'lines' },
  { x: 94, width: 126, height: 590, color: '#7a3f43', dark: '#8f4a4f', tint: 105, band: 'frame' },
  { x: 226, width: 118, height: 540, color: '#7f8d80', tint: 150, band: 'block' },
  { x: 478, width: 128, height: 570, color: '#4a5d80', dark: '#6f88b5', tint: 255, lean: -13 },
  { x: 638, width: 130, height: 600, color: '#2f3a4c', dark: '#46587a', tint: 95, band: 'lines' },
  { x: 774, width: 104, height: 480, color: '#a8803f', tint: 165, band: 'block' },
  { x: 884, width: 180, height: 555, color: '#54706a', tint: 125, band: 'lines' },
];

const variants = {
  // iOS puts its own dark background behind a transparent icon and colours a grey one itself.
  'icon.png': { background: '#f6f7f9', shelf: '#b9c1cb', fill: b => b.color },
  'icon-dark.png': { shelf: '#4b5561', fill: b => b.dark ?? b.color },
  'icon-tinted.png': { background: '#000', shelf: '#6e6e6e', fill: b => `rgb(${b.tint},${b.tint},${b.tint})` },
};

function isLight(color) {
  const [r, g, b] = color.startsWith('#') ? color.slice(1).match(/../g).map(c => parseInt(c, 16)) : color.match(/\d+/g).map(Number);
  return 0.299 * r + 0.587 * g + 0.114 * b > 140;
}

function band({ x, width, height, band: kind }, ink) {
  const top = shelfTop - height;
  const line = y => `<rect x="${x}" y="${y}" width="${width}" height="8" fill="${ink}" opacity=".6"/>`;
  if (kind === 'lines') return [top + 52, top + 74, shelfTop - 82, shelfTop - 60].map(line).join('');
  if (kind === 'block') return `<rect x="${x}" y="${shelfTop - 122}" width="${width}" height="62" fill="${ink}" opacity=".35"/>`;
  if (kind === 'frame') return `<rect x="${x + 22}" y="${top + 40}" width="${width - 44}" height="${height - 80}" rx="8" fill="none" stroke="${ink}" stroke-width="8" opacity=".6"/>`;
  return '';
}

function draw({ background, shelf, fill }) {
  const drawn = books.map(b => {
    const top = shelfTop - b.height, right = b.x + b.width, r = 12, color = fill(b);
    const turn = b.lean ? ` transform="rotate(${b.lean} ${b.x} ${shelfTop})"` : '';
    return `<g${turn}><path fill="${color}" d="M${b.x} ${shelfTop}V${top + r}q0-${r} ${r}-${r}H${right - r}q${r} 0 ${r} ${r}V${shelfTop}z"/>${band(b, isLight(color) ? '#2b3038' : '#f3efe6')}</g>`;
  });
  return `<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024">
    ${background ? `<rect width="1024" height="1024" fill="${background}"/>` : ''}
    ${drawn.join('')}<rect y="${shelfTop}" width="1024" height="44" fill="${shelf}"/></svg>`;
}

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1024, height: 1024 } });
  for (const [file, variant] of Object.entries(variants)) {
    await page.setContent(`<style>body{margin:0}svg{display:block}</style>${draw(variant)}`);
    await page.screenshot({ path: path.join(target, file), omitBackground: !variant.background });
  }
  await browser.close();
})();
