// Writes into screenshots/ a lossless WebP of each file of doc/screenshots that the site's pages name, and nothing else
// (ADR 0114, ADR 0146). Runs before `docusaurus build` and `start`.
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const site = dirname(dirname(fileURLToPath(import.meta.url)));
const source = join(site, '..', 'screenshots');
const target = join(site, 'screenshots');
const scanned = ['src', 'docs'].map((folder) => join(site, folder));
const pageFile = /\.(tsx?|jsx?|mdx?|css)$/;
const screenshotPath = /(@site\/screenshots)?\/(\d+-[a-z0-9-]+\/[A-Za-z0-9._-]+?)\.(png|jpe?g|webp|gif)\b/g;
const sourceExtensions = ['png', 'jpg', 'jpeg', 'webp'];

function* files(folder) {
  for (const entry of readdirSync(folder)) {
    const path = join(folder, entry);
    if (statSync(path).isDirectory()) yield* files(path);
    else if (pageFile.test(entry)) yield path;
  }
}

const used = new Map();
const problems = [];
for (const folder of scanned.filter(existsSync)) {
  for (const file of files(folder)) {
    const page = relative(site, file);
    for (const [named, prefix, stem, extension] of readFileSync(file, 'utf8').matchAll(screenshotPath)) {
      if (!prefix || extension !== 'webp') {
        problems.push(`${page} names ${named}; name it as @site/screenshots/${stem}.webp.`);
        continue;
      }
      const original = sourceExtensions.map((ext) => join(source, `${stem}.${ext}`)).find(existsSync);
      if (!original) problems.push(`${page} names ${named}, which is not in doc/screenshots as ${stem}.png.`);
      else used.set(`${stem}.webp`, original);
    }
  }
}

if (problems.length > 0) {
  for (const problem of problems) console.error(problem);
  process.exit(1);
}

if (existsSync(target)) {
  for (const entry of readdirSync(target, { recursive: true })) {
    const path = join(target, entry);
    if (statSync(path).isFile() && !used.has(relative(target, path))) rmSync(path);
  }
}

let written = 0;
for (const [path, original] of used) {
  const output = join(target, path);
  if (existsSync(output) && statSync(output).mtimeMs >= statSync(original).mtimeMs) continue;
  mkdirSync(dirname(output), { recursive: true });
  await sharp(original).webp({ lossless: true }).toFile(output);
  written++;
}
console.log(`${used.size} screenshots from doc/screenshots, ${written} converted to WebP.`);
