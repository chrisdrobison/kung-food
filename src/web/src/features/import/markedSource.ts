export interface TextSegment {
  text: string
  marked: boolean
}

/** Says which written lines to mark: as many of the same words as are still to check, the first ones first. */
export function markWrittenLines(lines: readonly string[], toCheck: readonly string[]) {
  const left = new Map<string, number>()
  for (const line of toCheck) left.set(line, (left.get(line) ?? 0) + 1)
  return lines.map((line) => {
    const count = left.get(line) ?? 0
    left.set(line, count - 1)
    return count > 0
  })
}

const escapePattern = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')

/** Reads only the line around the place, so a long text stays quick. */
function isWholeLine(text: string, start: number, end: number) {
  const next = text.indexOf('\n', end)
  return (
    /^[^\S\n]*(?:(?:[-*•·–]|\d+[.)](?=[^\S\n]))[^\S\n]*)?$/.test(text.slice(text.lastIndexOf('\n', start - 1) + 1, start)) &&
    /^[^\S\n]*$/.test(text.slice(end, next < 0 ? text.length : next))
  )
}

/**
 * Cuts running text into parts, marking each line to check once where it is written, whatever the spacing. A line of its own
 * is taken before the same words inside another. The parts joined are the text, unchanged.
 */
export function markTextSegments(text: string, toCheck: readonly string[]): TextSegment[] {
  const found: { start: number; end: number }[] = []
  for (const line of toCheck) {
    const words = line.trim().split(/\s+/).map(escapePattern).join('\\s+')
    if (!words) continue
    const places = [...text.matchAll(new RegExp(`(?<![\\p{L}\\p{N}])${words}(?![\\p{L}\\p{N}])`, 'gu'))]
      .map((match) => ({ start: match.index, end: match.index + match[0].length }))
      .filter((place) => found.every((other) => place.end <= other.start || place.start >= other.end))
    const place = places.find(({ start, end }) => isWholeLine(text, start, end)) ?? places[0]
    if (place) found.push(place)
  }

  const segments: TextSegment[] = []
  let from = 0
  for (const { start, end } of found.sort((a, b) => a.start - b.start)) {
    if (start > from) segments.push({ text: text.slice(from, start), marked: false })
    segments.push({ text: text.slice(start, end), marked: true })
    from = end
  }
  if (from < text.length) segments.push({ text: text.slice(from), marked: false })
  return segments
}
