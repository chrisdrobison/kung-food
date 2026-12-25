import postcss from 'postcss'
import { computeContrastRatio } from './contrast-lib.mjs'

const lightSelectors = new Set([':root', ':host', '.light', 'html'])
const adminDarkSelectors = new Set(['.dark.kf-admin', '.kf-admin.dark'])
const palette = /^--color-[a-z]+-\d+$/

/** Reads the custom properties each theme sees on <html>, cascaded: unlayered beats layered, later beats earlier. */
function readThemes(cssText) {
  const entries = Object.fromEntries(themeNames.map((theme) => [theme, new Map()]))
  let order = 0
  postcss.parse(cssText).walkRules((rule) => {
    let layered = false
    for (let p = rule.parent; p; p = p.parent) if (p.type === 'atrule' && p.name === 'layer') layered = true
    const forLight = rule.selectors.some((s) => lightSelectors.has(s))
    const forDark = forLight || rule.selectors.includes('.dark')
    const forCook = rule.selectors.includes('.kf-night')
    const forAdmin = forLight || rule.selectors.includes('.kf-admin')
    const forAdminDark = forDark || forAdmin || rule.selectors.some((s) => adminDarkSelectors.has(s))
    rule.walkDecls((decl) => {
      if (!decl.prop.startsWith('--')) return
      const entry = { value: decl.value, layered, order: order++ }
      // Cook mode resolves from its own scope; only the palette scales come from the root.
      const cookPalette = forLight && palette.test(decl.prop)
      for (const [theme, applies] of [['light', forLight], ['dark', forDark], ['cook', forCook || cookPalette], ['admin', forAdmin], ['admin-dark', forAdminDark]]) {
        if (!applies) continue
        const list = entries[theme].get(decl.prop) ?? []
        list.push(entry)
        entries[theme].set(decl.prop, list)
      }
    })
  })

  const pickWinningDeclaration = (list) =>
    list.reduce((best, e) =>
      !best || (best.layered && !e.layered) || (best.layered === e.layered && e.order > best.order) ? e : best,
    )
  const createResolver = (map) => {
    const resolve = (value, seen = new Set()) =>
      value.replace(/var\(\s*(--[\w-]+)\s*(?:,\s*([^)]*))?\)/g, (_, name, fallback) => {
        if (seen.has(name)) throw new Error(`circular var ${name}`)
        const list = map.get(name)
        if (!list) {
          if (fallback !== undefined) return resolve(fallback, seen)
          throw new Error(`undefined custom property ${name}`)
        }
        return resolve(pickWinningDeclaration(list).value, new Set(seen).add(name))
      })
    return resolve
  }
  return Object.fromEntries(themeNames.map((theme) => [theme, createResolver(entries[theme])]))
}

export const themeNames = ['light', 'dark', 'cook', 'admin', 'admin-dark']

export const textMin = 4.5
export const componentMin = 3

// Every foreground/background pairing the wrappers and shell put on screen.
// The bars are drawn in the app's themes and admin's; cook mode has none.
const appThemes = ['light', 'dark', 'admin', 'admin-dark']
const barPairs = [
  { fg: '--kf-bar-ink', bg: '--kf-bar', min: textMin, use: 'text on a bar' },
  { fg: '--kf-bar-muted', bg: '--kf-bar', min: textMin, use: 'muted text on a bar' },
  { fg: '--kf-bar-current-ink', bg: '--kf-bar-current', min: textMin, use: 'current destination on a bar' },
  { fg: '--kf-bar-focus', bg: '--kf-bar', min: componentMin, use: 'focus ring on a bar' },
  { fg: '--kf-mark-ink', bg: '--kf-mark', min: textMin, use: 'avatar and new mark' },
].map((pair) => ({ ...pair, themes: appThemes }))

// The initials of the people who gave a verdict. Cook mode draws them too; the colours are the same in every theme.
const personPairs = [1, 2, 3, 4, 5, 6].map((n) => ({
  fg: '--kf-mark-ink',
  bg: `--kf-person-${n}`,
  min: textMin,
  use: `initial on person colour ${n}`,
  themes: appThemes,
}))

// Cook mode draws the covers too; the colours are the same in every theme.
const coverPairs = ['citrus', 'mushroom', 'fish', 'bowl', 'loaf', 'cake', 'poultry', 'meat', 'leaf', 'noodles', 'egg', 'root', 'cup'].map((name) => ({
  fg: `--kf-cover-${name}-ink`,
  bg: `--kf-cover-${name}`,
  min: componentMin,
  use: `${name} cover drawing`,
  themes: appThemes,
}))

// The name of a cookbook on its band, and the mark on its chosen swatch.
const bookPairs = ['green', 'rust', 'saffron', 'blue', 'cream', 'plum'].map((name) => ({
  fg: `--kf-book-${name}-ink`,
  bg: `--kf-book-${name}`,
  min: textMin,
  use: `name on a ${name} cookbook`,
  themes: appThemes,
}))

// Cook mode's saffron: the OK button of a finished timer, and the progress and timer bars.
const cookPairs = [
  { fg: '--ui-primary', bg: '--kf-on-primary', min: textMin, use: 'label of OK on a finished timer' },
  { fg: '--ui-primary', bg: '--kf-ground', min: componentMin, use: 'progress bar, timer bar and time button outline' },
].map((pair) => ({ ...pair, themes: ['cook'] }))

export const pairs = [
  ...cookPairs,
  ...barPairs,
  ...coverPairs,
  ...bookPairs,
  ...personPairs,
  ...['--kf-ground', '--kf-surface', '--kf-sunken', '--kf-line'].flatMap((bg) => [
    { fg: '--kf-ink', bg, min: textMin, use: 'body text' },
    { fg: '--kf-muted', bg, min: textMin, use: 'muted text' },
  ]),
  { fg: '--kf-on-primary', bg: '--ui-primary', min: textMin, use: 'primary button label' },
  { fg: '--kf-on-picture-ink', bg: '--kf-on-picture', min: textMin, use: 'button label on a photo', themes: appThemes },
  { fg: '--kf-ink', bg: '--kf-caution-bg', min: textMin, use: 'ingredient line to check' },
  { fg: '--kf-on-cook', bg: '--kf-cook', min: textMin, use: 'Start cooking label', themes: appThemes },
  ...['--kf-surface', '--kf-ground', '--kf-tint'].map((bg) => ({ fg: '--kf-cook-text', bg, min: textMin, use: 'step number and orange text', themes: appThemes })),
  ...['--kf-ink', '--kf-muted', '--kf-link'].map((fg) => ({ fg, bg: '--kf-tint', min: textMin, use: 'text on a page header', themes: appThemes })),
  { fg: '--kf-accent-soft-ink', bg: '--kf-accent-soft', min: textMin, use: 'soft accent' },
  { fg: '--kf-ink', bg: '--kf-accent-soft', min: textMin, use: 'text on today\'s column' },
  { fg: '--kf-muted', bg: '--kf-accent-soft', min: textMin, use: 'muted text on today\'s column' },
  { fg: '--kf-bad-ink', bg: '--kf-tint', min: textMin, use: 'allergies of the person under the pointer', themes: appThemes },
  { fg: '--kf-caution-ink', bg: '--kf-tint', min: textMin, use: 'dislikes of the person under the pointer', themes: appThemes },
  { fg: '--kf-bad-ink', bg: '--kf-accent-soft', min: textMin, use: 'allergies of the person whose panel is open' },
  { fg: '--kf-caution-ink', bg: '--kf-accent-soft', min: textMin, use: 'dislikes of the person whose panel is open' },
  ...['--kf-surface', '--kf-ground', '--kf-sunken'].flatMap((bg) => [
    { fg: '--kf-link', bg, min: textMin, use: 'link and primary-coloured text' },
    { fg: '--kf-link', bg, min: componentMin, use: 'primary-coloured indicator' },
  ]),
  { fg: '--kf-bad-ink', bg: '--kf-bad-line', min: textMin, use: 'delete button label under the pointer' },
  ...['--kf-surface', '--kf-ground', '--kf-sunken'].map((bg) => ({
    fg: '--ui-error',
    bg,
    min: textMin,
    use: 'error text',
  })),
  ...['--kf-surface', '--kf-ground', '--kf-sunken'].flatMap((bg) => [
    { fg: '--kf-line-strong', bg, min: componentMin, use: 'field, select and checkbox boundary' },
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
  for (const theme of themeNames) {
    for (const pair of pairs) {
      if (pair.themes && !pair.themes.includes(theme)) continue
      try {
        const ratio = computeContrastRatio(themes[theme](`var(${pair.fg})`), themes[theme](`var(${pair.bg})`))
        results.push({ theme, ...pair, ratio, ok: ratio >= pair.min })
      } catch (e) {
        results.push({ theme, ...pair, ratio: NaN, ok: false, error: e.message })
      }
    }
  }
  return results
}
