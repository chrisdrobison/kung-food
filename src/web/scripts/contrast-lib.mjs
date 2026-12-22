const clampToUnit = (n) => Math.min(1, Math.max(0, n))

function convertOklchToLinear(l, c, hDeg) {
  const h = (hDeg * Math.PI) / 180
  const a = c * Math.cos(h)
  const b = c * Math.sin(h)
  const l_ = (l + 0.3963377774 * a + 0.2158037573 * b) ** 3
  const m_ = (l - 0.1055613458 * a - 0.0638541728 * b) ** 3
  const s_ = (l - 0.0894841775 * a - 1.291485548 * b) ** 3
  return [
    4.0767416621 * l_ - 3.3077115913 * m_ + 0.2309699292 * s_,
    -1.2684380046 * l_ + 2.6097574011 * m_ - 0.3413193965 * s_,
    -0.0041960863 * l_ - 0.7034186147 * m_ + 1.707614701 * s_,
  ].map(clampToUnit)
}

const toLinear = (v) => {
  const s = v / 255
  return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4
}

/** Parses a colour to linear-light sRGB [r, g, b]; throws for what it cannot read. */
export function parseColor(value) {
  const text = value.trim()
  let m = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(text)
  if (m) {
    const h = m[1].length === 3 ? [...m[1]].map((c) => c + c).join('') : m[1]
    return [0, 2, 4].map((i) => toLinear(parseInt(h.slice(i, i + 2), 16)))
  }
  m = /^rgba?\(\s*([\d.]+)[\s,]+([\d.]+)[\s,]+([\d.]+)\s*(?:[,/]\s*[\d.%]+\s*)?\)$/i.exec(text)
  if (m) return [m[1], m[2], m[3]].map((v) => toLinear(Number(v)))
  m = /^oklch\(\s*([\d.]+)(%?)\s+([\d.]+)\s+([\d.]+)(?:deg)?\s*(?:\/\s*[\d.%]+\s*)?\)$/i.exec(text)
  if (m) return convertOklchToLinear(m[2] ? Number(m[1]) / 100 : Number(m[1]), Number(m[3]), Number(m[4]))
  throw new Error(`cannot read colour "${value}"`)
}

export function computeContrastRatio(foreground, background) {
  const computeLuminance = ([r, g, b]) => 0.2126 * r + 0.7152 * g + 0.0722 * b
  const [hi, lo] = [computeLuminance(parseColor(foreground)), computeLuminance(parseColor(background))].sort((a, b) => b - a)
  return (hi + 0.05) / (lo + 0.05)
}
