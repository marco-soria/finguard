// Renders the favicon set from the SVG master src/frontend/finguard-web/public/favicon.svg (D-334):
//   public/favicon.ico           16, 32 and 48 px PNG images in one ICO container
//   public/apple-touch-icon.png  180 x 180, opaque (iOS rounds the corners itself)
// Uses the frontend's Playwright (Chromium) and no other package. Run from the repo root after `pnpm install`:
//   node scripts/render-favicons.mjs [--preview <dir>]
// --preview also writes favicon-16.png, favicon-32.png and favicon-180.png to <dir> for review.
import { createRequire } from 'node:module';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const web = join(dirname(fileURLToPath(import.meta.url)), '..', 'src', 'frontend', 'finguard-web');
const pub = join(web, 'public');

let chromium;
try {
  ({ chromium } = createRequire(join(web, 'package.json'))('@playwright/test'));
} catch {
  console.error(
    'Cannot resolve @playwright/test from src/frontend/finguard-web. Run `pnpm install --frozen-lockfile` and ' +
      '`pnpm exec playwright install chromium` there first.',
  );
  process.exit(1);
}

const svg = readFileSync(join(pub, 'favicon.svg'), 'utf8');
const browser = await chromium.launch();
const page = await browser.newPage();

/** PNG of the master at `size` px; `background` fills the transparent corners when set. */
async function render(size, background = 'transparent') {
  await page.setViewportSize({ width: size, height: size });
  const src = `data:image/svg+xml;base64,${Buffer.from(svg).toString('base64')}`;
  await page.setContent(
    `<body style="margin:0;background:${background}"><img src="${src}" width="${size}" height="${size}" style="display:block"></body>`,
  );
  await page.locator('img').evaluate((img) => img.decode());
  return page.screenshot({ omitBackground: background === 'transparent' });
}

/** ICO container with embedded PNG images (supported since Windows Vista and by every current browser). */
function ico(images) {
  const header = Buffer.alloc(6 + 16 * images.length);
  header.writeUInt16LE(1, 2); // type: icon
  header.writeUInt16LE(images.length, 4);
  let offset = header.length;
  images.forEach(({ size, png }, i) => {
    const entry = 6 + 16 * i;
    header.writeUInt8(size % 256, entry); // 0 means 256
    header.writeUInt8(size % 256, entry + 1);
    header.writeUInt16LE(1, entry + 4); // colour planes
    header.writeUInt16LE(32, entry + 6); // bits per pixel
    header.writeUInt32LE(png.length, entry + 8);
    header.writeUInt32LE(offset, entry + 12);
    offset += png.length;
  });
  return Buffer.concat([header, ...images.map((image) => image.png)]);
}

const images = [];
for (const size of [16, 32, 48]) {
  images.push({ size, png: await render(size) });
}
writeFileSync(join(pub, 'favicon.ico'), ico(images));
const touch = await render(180, '#09090b');
writeFileSync(join(pub, 'apple-touch-icon.png'), touch);

const previewAt = process.argv.indexOf('--preview');
if (previewAt > 0) {
  const dir = process.argv[previewAt + 1];
  mkdirSync(dir, { recursive: true });
  writeFileSync(join(dir, 'favicon-16.png'), images[0].png);
  writeFileSync(join(dir, 'favicon-32.png'), images[1].png);
  writeFileSync(join(dir, 'favicon-180.png'), await render(180));
}

await browser.close();
console.log('Wrote public/favicon.ico (16, 32, 48) and public/apple-touch-icon.png (180).');
