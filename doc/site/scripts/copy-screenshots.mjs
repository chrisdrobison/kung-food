// Copies into screenshots/ only the files of doc/screenshots that the site's pages name, so a deploy
// publishes those and not the whole folder (ADR 0111). Runs before `docusaurus build` and `start`.
import { cpSync, existsSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const site = dirname(dirname(fileURLToPath(import.meta.url)));
const source = join(site, '..', 'screenshots');
const target = join(site, 'screenshots');
const scanned = ['src', 'docs'].map((folder) => join(site, folder));
const pageFile = /\.(tsx?|jsx?|mdx?|css)$/;
const screenshotPath = /\/(\d+-[a-z0-9-]+\/[A-Za-z0-9._-]+\.(?:png|jpe?g|webp|gif))\b/g;

function* files(folder) {
  for (const entry of readdirSync(folder)) {
    const path = join(folder, entry);
    if (statSync(path).isDirectory()) yield* files(path);
    else if (pageFile.test(entry)) yield path;
  }
}

const used = new Map();
for (const folder of scanned.filter(existsSync)) {
  for (const file of files(folder)) {
    for (const [, path] of readFileSync(file, 'utf8').matchAll(screenshotPath)) {
      if (!used.has(path)) used.set(path, relative(site, file));
    }
  }
}

const missing = [...used].filter(([path]) => !existsSync(join(source, path)));
if (missing.length > 0) {
  for (const [path, page] of missing) console.error(`${page} names /${path}, which is not in doc/screenshots.`);
  process.exit(1);
}

rmSync(target, { recursive: true, force: true });
for (const path of used.keys()) cpSync(join(source, path), join(target, path));
console.log(`Copied ${used.size} screenshots from doc/screenshots.`);
