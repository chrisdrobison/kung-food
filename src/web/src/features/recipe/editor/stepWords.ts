interface Span {
  start: number
  length: number
}

const escapeForPattern = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')

/** The word as it is, and with or without a final s or es. */
function listForms(word: string) {
  const forms = [word, `${word}s`, `${word}es`]
  if (/es$/i.test(word)) forms.push(word.slice(0, -2))
  if (/s$/i.test(word)) forms.push(word.slice(0, -1))
  return forms.filter(Boolean).sort((a, b) => b.length - a.length)
}

function findWords(text: string, words: string, taken: Span[]): Span | null {
  const forms = listForms(words).map(escapeForPattern).join('|')
  const pattern = new RegExp(`(?<![\\p{L}\\p{N}])(?:${forms})(?![\\p{L}\\p{N}])`, 'giu')
  for (const match of text.matchAll(pattern)) {
    const span = { start: match.index, length: match[0].length }
    if (!taken.some((other) => span.start < other.start + other.length && other.start < span.start + span.length)) return span
  }
  return null
}

/** Where to link a food in a step: where the step says its name, else its last word, else in brackets added at the end. */
export function placeNameInStep(text: string, name: string, taken: Span[]): { text: string } & Span {
  const found = findWords(text, name, taken) ?? findWords(text, name.split(/\s+/).at(-1)!, taken)
  if (found) return { text, ...found }
  const before = text.trimEnd()
  if (!before) return { text: name, start: 0, length: name.length }
  return { text: `${before} (${name})`, start: before.length + 2, length: name.length }
}
