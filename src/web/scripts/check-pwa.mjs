import { cpSync, existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const root = new URL('../', import.meta.url).pathname
const dist = join(root, 'dist')

const theme = readFileSync(join(root, 'src/theme.css'), 'utf8')
const readColorToken = (name) => new RegExp(`--${name}:\\s*(#[0-9a-f]{3,6})\\s*;`, 'i').exec(theme)?.[1].toLowerCase()
const tokens = { theme: readColorToken('color-forest-800'), background: readColorToken('kf-ground') }

const readPngSize = (file) => {
  const b = readFileSync(file)
  return b.subarray(1, 4).toString() === 'PNG' ? `${b.readUInt32BE(16)}x${b.readUInt32BE(20)}` : null
}

function inspect(dir) {
  const problems = []
  const recordProblem = (m) => problems.push(m)
  const read = (name) => (existsSync(join(dir, name)) ? readFileSync(join(dir, name), 'utf8') : null)

  const html = read('index.html')
  const raw = read('manifest.webmanifest')
  if (!html) recordProblem('index.html is missing')
  if (!raw) return [...problems, 'manifest.webmanifest is missing']
  if (html && !/<link[^>]+rel="manifest"/.test(html)) recordProblem('index.html does not link the manifest')

  let manifest
  try {
    manifest = JSON.parse(raw)
  } catch {
    return [...problems, 'manifest.webmanifest is not valid JSON']
  }
  for (const key of ['name', 'short_name', 'start_url', 'scope', 'id']) {
    if (typeof manifest[key] !== 'string' || !manifest[key]) recordProblem(`manifest ${key} is missing`)
  }
  if (!['standalone', 'fullscreen', 'minimal-ui'].includes(manifest.display)) recordProblem(`manifest display "${manifest.display}" is not installable`)
  if (manifest.start_url && !manifest.start_url.startsWith('/')) recordProblem('manifest start_url is not on our own origin')
  if (manifest.theme_color?.toLowerCase() !== tokens.theme) recordProblem(`manifest theme_color ${manifest.theme_color} is not the primary token ${tokens.theme}`)
  if (manifest.background_color?.toLowerCase() !== tokens.background) recordProblem(`manifest background_color ${manifest.background_color} is not the ground token ${tokens.background}`)

  const share = manifest.share_target
  const params = share?.params
  if (!share) recordProblem('manifest has no share_target')
  else if (share.action !== '/recipes/import') recordProblem(`manifest share_target action "${share.action}" is not /recipes/import`)
  else if (String(share.method).toUpperCase() !== 'GET') recordProblem(`manifest share_target method "${share.method}" is not GET`)
  else if (params?.title !== 'title' || params?.text !== 'text' || params?.url !== 'url' || Object.keys(params).length !== 3)
    recordProblem('manifest share_target params are not title, text and url')

  const icons = manifest.icons ?? []
  const resolveIconFile = (i) => join(dir, String(i.src).replace(/^\//, ''))
  for (const size of ['192x192', '512x512']) {
    const hit = icons.find((i) => i.sizes === size && i.type === 'image/png' && !i.purpose?.includes('maskable'))
    if (!hit) recordProblem(`manifest has no ${size} PNG icon`)
    else if (!existsSync(resolveIconFile(hit)) || readPngSize(resolveIconFile(hit)) !== size) recordProblem(`icon ${hit.src} is not a ${size} PNG in dist`)
  }
  if (!icons.some((i) => i.purpose?.includes('maskable'))) recordProblem('manifest has no maskable icon')

  const sw = read('sw.js')
  if (!sw) return [...problems, 'sw.js is missing']
  const precached = [...sw.matchAll(/url:\s*"([^"]+)"/g)].map((m) => m[1])
  const has = (re) => precached.some((u) => re.test(u))
  if (!has(/^index\.html$/)) recordProblem('service worker does not precache index.html')
  if (!has(/\.js$/) || !has(/\.css$/)) recordProblem('service worker does not precache the bundled scripts and styles')
  if (!has(/\.woff2$/)) recordProblem('service worker does not precache the fonts')
  for (const i of icons) if (!precached.includes(String(i.src).replace(/^\//, ''))) recordProblem(`service worker does not precache icon ${i.src}`)
  const assets = existsSync(join(dir, 'assets')) ? readdirSync(join(dir, 'assets')) : []
  for (const f of assets.filter((f) => f.endsWith('.js'))) if (!precached.includes(`assets/${f}`)) recordProblem(`service worker does not precache the route script assets/${f}`)
  if (!precached.includes('manifest.webmanifest')) recordProblem('service worker does not precache the manifest')
  if (precached.some((u) => /^(?:[a-z]+:)?\/\//i.test(u))) recordProblem('service worker precaches an outside origin')
  if (precached.some((u) => /^\/?api\//.test(u))) recordProblem('service worker precaches an API path')
  if (!/NavigationRoute\(/.test(sw) || !sw.includes('/^\\/api\\//')) recordProblem('navigation fallback does not exclude /api/')
  if (/registerRoute\(\s*\/|StaleWhileRevalidate|NetworkFirst|CacheFirst/.test(sw)) recordProblem('service worker caches requests at runtime')
  return problems
}

let failed = false
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}${ok || !detail ? '' : `: ${detail}`}`)
  if (!ok) failed = true
}

check('design tokens found in src/theme.css', Boolean(tokens.theme && tokens.background))
if (!existsSync(join(dist, 'index.html'))) {
  check('dist exists (run npm run build first)', false)
  process.exit(1)
}

const real = inspect(dist)
check('built output has an installable manifest and a service worker precaching the shell', real.length === 0, real.join('; '))

const work = mkdtempSync(join(tmpdir(), 'check-pwa-'))
const checkBrokenBuild = (name, mutate, expected) => {
  const copy = join(work, name)
  cpSync(dist, copy, { recursive: true })
  mutate(copy)
  const found = inspect(copy)
  check(`bad input: ${name}`, found.some((p) => expected.test(p)), found.join('; ') || 'no problems reported')
}
const editManifest = (change) => (dir) => {
  const file = join(dir, 'manifest.webmanifest')
  const m = JSON.parse(readFileSync(file, 'utf8'))
  change(m)
  writeFileSync(file, JSON.stringify(m))
}
checkBrokenBuild('no share target', editManifest((m) => delete m.share_target), /no share_target/)
checkBrokenBuild('POST share target', editManifest((m) => (m.share_target.method = 'POST')), /share_target method/)
checkBrokenBuild('share target to another page', editManifest((m) => (m.share_target.action = '/')), /share_target action/)
checkBrokenBuild('share target with other params', editManifest((m) => (m.share_target.params = { text: 'text' })), /share_target params/)
checkBrokenBuild('no manifest', (d) => rmSync(join(d, 'manifest.webmanifest')), /manifest.webmanifest is missing/)
checkBrokenBuild('no 512 icon', editManifest((m) => (m.icons = m.icons.filter((i) => i.sizes !== '512x512'))), /512x512/)
checkBrokenBuild('browser display mode', editManifest((m) => (m.display = 'browser')), /display/)
checkBrokenBuild('off-token theme colour', editManifest((m) => (m.theme_color = '#ff0000')), /theme_color/)
checkBrokenBuild('no service worker', (d) => rmSync(join(d, 'sw.js')), /sw.js is missing/)
checkBrokenBuild('shell not precached', (d) => writeFileSync(join(d, 'sw.js'), 'self.skipWaiting()'), /precache/)
checkBrokenBuild(
  'route script not precached',
  (d) => {
    const sw = readFileSync(join(d, 'sw.js'), 'utf8')
    const chunk = readdirSync(join(d, 'assets')).find((f) => /^RecipesPage-.*\.js$/.test(f))
    writeFileSync(join(d, 'sw.js'), sw.replace(new RegExp(`\\{[^{}]*assets/${chunk}[^{}]*\\},?`), ''))
  },
  /route script/,
)
rmSync(work, { recursive: true, force: true })

process.exit(failed ? 1 : 0)
