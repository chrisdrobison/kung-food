import postcss from 'postcss'
import { contrast } from './contrast-lib.mjs'

const lightSelectors = new Set([':root', ':host', '.light', 'html'])

// Cascade the custom properties each theme sees on <html>: unlayered beats layered, later beats earlier.
function readThemes(cssText) {
  const entries = { light: new Map(), dark: new Map() }
  let order = 0
  postcss.parse(cssText).walkRules((rule) => {
    let layered = false
    for (let p = rule.parent; p; p = p.parent) if (p.type === 'atrule' && p.name === 'layer') layered = true
    const forLight = rule.selectors.some((s) => lightSelectors.has(s))
    const forDark = forLight || rule.selectors.includes('.dark')
    rule.walkDecls((decl) => {
      if (!decl.prop.startsWith('--')) return
      const entry = { value: decl.value, layered, order: order++ }
      for (const [theme, applies] of [['light', forLight], ['dark', forDark]]) {
        if (!applies) continue
        const list = entries[theme].get(decl.prop) ?? []
        list.push(entry)
        entries[theme].set(decl.prop, list)
      }
    })
  })

  const winner = (list) =>
    list.reduce((best, e) =>
      !best || (best.layered && !e.layered) || (best.layered === e.layered && e.order > best.order) ? e : best,
    )
  const resolver = (map) => {
    const resolve = (value, seen = new Set()) =>
      value.replace(/var\(\s*(--[\w-]+)\s*(?:,\s*([^)]*))?\)/g, (_, name, fallback) => {
        if (seen.has(name)) throw new Error(`circular var ${name}`)
        const list = map.get(name)
        if (!list) {
          if (fallback !== undefined) return resolve(fallback, seen)
          throw new Error(`undefined custom property ${name}`)
        }
        return resolve(winner(list).value, new Set(seen).add(name))
      })
    return resolve
  }
  return { light: resolver(entries.light), dark: resolver(entries.dark) }
}

export const textMin = 4.5
export const componentMin = 3

// Every foreground/background pairing the wrappers and shell put on screen.
export const pairs = [
  ...['--kf-ground', '--kf-surface', '--kf-sunken', '--kf-line'].flatMap((bg) => [
    { fg: '--kf-ink', bg, min: textMin, use: 'body text' },
    { fg: '--kf-muted', bg, min: textMin, use: 'muted text' },
  ]),
  { fg: '--ui-text-inverted', bg: '--ui-primary', min: textMin, use: 'primary button label' },
  ...['--kf-surface', '--kf-ground'].flatMap((bg) => [
    { fg: '--ui-primary', bg, min: textMin, use: 'primary-coloured text' },
    { fg: '--ui-primary', bg, min: componentMin, use: 'primary boundary and indicator' },
  ]),
  ...['--kf-surface', '--kf-ground', '--kf-sunken'].flatMap((bg) => [
    { fg: '--ui-error', bg, min: textMin, use: 'error text' },
    { fg: '--kf-line-strong', bg, min: componentMin, use: 'input, outline button and option boundary' },
    { fg: '--kf-focus', bg, min: componentMin, use: 'focus ring' },
  ]),
  ...['good', 'caution', 'bad'].map((tone) => ({
    fg: `--kf-${tone}-ink`,
    bg: `--kf-${tone}-bg`,
    min: textMin,
    use: `${tone} chip text`,
  })),
]

export function evaluate(css) {
  const themes = readThemes(css)
  const results = []
  for (const theme of ['light', 'dark']) {
    for (const pair of pairs) {
      try {
        const ratio = contrast(themes[theme](`var(${pair.fg})`), themes[theme](`var(${pair.bg})`))
        results.push({ theme, ...pair, ratio, ok: ratio >= pair.min })
      } catch (e) {
        results.push({ theme, ...pair, ratio: NaN, ok: false, error: e.message })
      }
    }
  }
  return results
}
