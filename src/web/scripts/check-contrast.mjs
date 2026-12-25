import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { evaluate, themeNames } from './contrast-pairs.mjs'

let failed = false

const scope = `--kf-ground: #ffffff; --kf-surface: #ffffff; --kf-sunken: #ffffff; --kf-link: #000000;
    --kf-bar: #000000; --kf-bar-ink: #ffffff; --kf-bar-muted: #ffffff; --kf-bar-focus: #ffffff; --kf-bar-current: #ffffff;
    --kf-bar-current-ink: #000000; --kf-mark: #ffffff; --kf-mark-ink: #000000; --kf-bad-line: #ffffff;
    --kf-line: #ffffff; --kf-ink: #000000; --kf-muted: #000000; --kf-primary: #000000;
    --ui-primary: var(--kf-primary); --kf-on-primary: #ffffff; --kf-accent-soft: #ffffff;
    --kf-accent-soft-ink: #000000; --ui-error: #000000; --kf-line-strong: #000000; --kf-focus: #000000;
    --kf-good-ink: #000000; --kf-good-bg: #ffffff; --kf-caution-ink: #000000; --kf-caution-bg: #ffffff;
    --kf-bad-ink: #000000; --kf-bad-bg: #ffffff;
    --kf-on-picture: #000000; --kf-on-picture-ink: #ffffff;
    --kf-tint: #ffffff; --kf-cook: #000000; --kf-on-cook: #ffffff; --kf-cook-text: #000000;
    ${[1, 2, 3, 4, 5, 6].map((n) => `--kf-person-${n}: #ffffff;`).join(' ')}
    ${['green', 'rust', 'saffron', 'blue', 'cream', 'plum'].map((name) => `--kf-book-${name}: #ffffff; --kf-book-${name}-ink: #000000;`).join(' ')}
    ${['citrus', 'mushroom', 'fish', 'bowl', 'loaf', 'cake', 'poultry', 'meat', 'leaf', 'noodles', 'egg', 'root', 'cup'].map((name) => `--kf-cover-${name}: #ffffff; --kf-cover-${name}-ink: #000000;`).join(' ')}`
const known = `:root { ${scope} } .kf-night { ${scope} } .kf-admin { ${scope} } .dark.kf-admin { ${scope} }`
const worse = known.replaceAll('--kf-muted: #000000', '--kf-muted: #8a988f')
const badRun = evaluate(worse)
const isFlagged = (theme) => badRun.some((r) => r.theme === theme && r.fg === '--kf-muted' && !r.ok)
const selfTestOk = evaluate(known).every((r) => r.ok) && themeNames.every(isFlagged)
console.log(`${selfTestOk ? 'ok  ' : 'FAIL'} self-test: a known-bad pair is flagged and a good set passes`)
if (!selfTestOk) failed = true

const assets = new URL('../dist/assets/', import.meta.url).pathname
if (!existsSync(assets)) {
  console.error('FAIL dist/assets is missing; run npm run build first')
  process.exit(1)
}
const css = readdirSync(assets)
  .filter((f) => f.endsWith('.css'))
  .map((f) => readFileSync(join(assets, f), 'utf8'))
  .join('\n')

const results = evaluate(css)
for (const r of results) {
  const detail = r.error ? r.error : `${r.ratio.toFixed(2)}:1 (needs ${r.min}:1)`
  if (!r.ok) failed = true
  console.log(`${r.ok ? 'ok  ' : 'FAIL'} [${r.theme}] ${r.use}: ${r.fg} on ${r.bg} ${detail}`)
}
for (const theme of themeNames) {
  const lowest = results
    .filter((r) => r.theme === theme && !r.error)
    .sort((a, b) => a.ratio / a.min - b.ratio / b.min)[0]
  if (lowest) console.log(`lowest margin in ${theme}: ${lowest.use}, ${lowest.fg} on ${lowest.bg}, ${lowest.ratio.toFixed(2)}:1`)
}

process.exit(failed ? 1 : 0)
