import { readdirSync, readFileSync, existsSync } from 'node:fs'
import { join } from 'node:path'
import postcss from 'postcss'

const dist = new URL('../dist/', import.meta.url).pathname
const assets = join(dist, 'assets')
if (!existsSync(assets)) {
  console.error('FAIL dist/assets is missing; run npm run build first')
  process.exit(1)
}

const files = readdirSync(assets)
const cssFiles = files.filter((f) => f.endsWith('.css'))
const fontFiles = files.filter((f) => f.endsWith('.woff2'))

const expected = {
  ground: '#FFFFFF',
  surface: '#FFFFFF',
  bar: '#143629',
  sunken: '#F1F4F0',
  line: '#DFE5DF',
  ink: '#131A16',
  muted: '#56635B',
  primary: '#173F30',
  onPrimary: '#FFFFFF',
  accentSoft: '#DFF0E8',
  accentSoftInk: '#173F30',
}

const root = postcss.parse(cssFiles.map((f) => readFileSync(join(assets, f), 'utf8')).join('\n'))

const rootSelectors = new Set([':root', ':host', '.light', 'html'])
const props = new Map()
const rules = []
let order = 0
root.walkRules((rule) => {
  let layered = false
  for (let p = rule.parent; p; p = p.parent) if (p.type === 'atrule' && p.name === 'layer') layered = true
  const selectors = rule.selectors
  const isRoot = selectors.some((s) => rootSelectors.has(s))
  rule.walkDecls((decl) => {
    const entry = { value: decl.value, layered, order: order++ }
    if (isRoot && decl.prop.startsWith('--')) {
      const list = props.get(decl.prop) ?? []
      list.push(entry)
      props.set(decl.prop, list)
    }
    rules.push({ selectors, prop: decl.prop, ...entry })
  })
})

const pickWinningDeclaration = (list) =>
  list.reduce((best, e) =>
    !best || (best.layered && !e.layered) || (best.layered === e.layered && e.order > best.order) ? e : best,
  )

function resolve(value, seen = new Set()) {
  return value.replace(/var\(\s*(--[\w-]+)\s*(?:,\s*([^)]*))?\)/g, (_, name, fallback) => {
    if (seen.has(name)) throw new Error(`circular var ${name}`)
    const list = props.get(name)
    if (!list) {
      if (fallback !== undefined) return resolve(fallback, seen)
      throw new Error(`undefined custom property ${name}`)
    }
    return resolve(pickWinningDeclaration(list).value, new Set(seen).add(name))
  })
}

function readRuleValue(selector, prop) {
  const matches = rules.filter((r) => r.selectors.includes(selector) && r.prop === prop)
  if (matches.length === 0) throw new Error(`no ${selector} rule sets ${prop}`)
  return resolve(pickWinningDeclaration(matches).value)
}

const normaliseHex = (v) => {
  const m = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(v.trim())
  if (!m) return v.trim()
  const h = m[1].length === 3 ? [...m[1]].map((c) => c + c).join('') : m[1]
  return `#${h.toUpperCase()}`
}

let failed = false
const check = (name, actual, wanted) => {
  const ok = actual === wanted
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}: ${actual}${ok ? '' : ` (expected ${wanted})`}`)
  if (!ok) failed = true
}
const attempt = (name, fn, wanted) => {
  try {
    check(name, fn(), wanted)
  } catch (e) {
    console.log(`FAIL ${name}: ${e.message}`)
    failed = true
  }
}

attempt('solid primary button background (.bg-primary)', () => normaliseHex(readRuleValue('.bg-primary', 'background-color')), expected.primary)
attempt('solid primary button text (.text-inverted)', () => normaliseHex(readRuleValue('.text-inverted', 'color')), expected.onPrimary)
attempt('page ground (body background)', () => normaliseHex(readRuleValue('body', 'background-color')), expected.ground)
attempt('page ink (body color)', () => normaliseHex(readRuleValue('body', 'color')), expected.ink)
attempt('surface (.bg-default)', () => normaliseHex(readRuleValue('.bg-default', 'background-color')), expected.surface)
attempt('sunken (.bg-elevated)', () => normaliseHex(readRuleValue('.bg-elevated', 'background-color')), expected.sunken)
attempt('line (.border-default)', () => normaliseHex(readRuleValue('.border-default', 'border-color')), expected.line)
attempt('muted ink (.text-muted)', () => normaliseHex(readRuleValue('.text-muted', 'color')), expected.muted)
attempt('side bar and tab bar (.bg-bar)', () => normaliseHex(readRuleValue('.bg-bar', 'background-color')), expected.bar)
attempt('primary-coloured text (.text-primary)', () => normaliseHex(readRuleValue('.text-primary', 'color')), expected.primary)
attempt('primary-coloured text takes the link colour', () => pickWinningDeclaration(props.get('--text-color-primary') ?? []).value, 'var(--kf-link)')
attempt('current destination ground (.bg-accent-soft)', () => normaliseHex(readRuleValue('.bg-accent-soft', 'background-color')), expected.accentSoft)
attempt('current destination text (.text-accent-soft-ink)', () => normaliseHex(readRuleValue('.text-accent-soft-ink', 'color')), expected.accentSoftInk)

const extractFontFamily = (v) => v.split(',')[0].replace(/["']/g, '').trim()
attempt('body font', () => extractFontFamily(resolve(readRuleValue('html', 'font-family'))), 'Inter Variable')
attempt('heading font (h1-h6)', () => extractFontFamily(readRuleValue('h1', 'font-family')), 'Bricolage Grotesque Variable')

const faces = []
root.walkAtRules('font-face', (at) => {
  const decl = {}
  at.walkDecls((d) => (decl[d.prop] = d.value))
  faces.push(decl)
})
for (const name of ['Inter Variable', 'Bricolage Grotesque Variable']) {
  const face = faces.find((f) => f['font-family']?.replace(/["']/g, '') === name)
  const url = face && /url\(["']?([^)"']+)["']?\)/.exec(face.src)?.[1]
  const served = url && existsSync(join(dist, url.replace(/^\.?\//, '')))
  check(`@font-face ${name} points at a file in dist`, Boolean(served), true)
}
check('woff2 files in dist/assets', fontFiles.length >= 2, true)

const outside =
  /(?:fonts\.googleapis\.com|fonts\.gstatic\.com|fonts\.bunny\.net|use\.typekit\.net|rsms\.me|cdn\.jsdelivr\.net|unpkg\.com|cdnjs\.cloudflare\.com|fontsource\.org|fonts\.cdnfonts\.com)/i
const listEveryFile = (dir) =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory() ? listEveryFile(join(dir, e.name)) : [join(dir, e.name)],
  )
const offenders = listEveryFile(dist)
  .filter((f) => /\.(css|js|html|map|json|webmanifest)$/.test(f))
  .filter((f) => outside.test(readFileSync(f, 'utf8')))
check('built files referencing an outside font origin', offenders.length, 0)
offenders.forEach((f) => console.log(`     ${f}`))

process.exit(failed ? 1 : 0)
