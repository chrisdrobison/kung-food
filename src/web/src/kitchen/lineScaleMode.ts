import type { ScaleMode } from './scaleMode'

const before = String.raw`(?<![\p{L}\p{N}_])`
const after = String.raw`(?![\p{L}\p{N}_])`
const buildPhrasesRegex = (list: string[]) => new RegExp(`${before}(${list.join('|')})${after}`, 'u')

const more = buildPhrasesRegex(['more', 'extra'])
const fixedPhrases = buildPhrasesRegex([
  'for greasing',
  'to grease',
  'for the pan',
  'for the tin',
  'for the dish',
  'for frying',
  'for deep frying',
  'for deep-frying',
  'for shallow frying',
  'for shallow-frying',
  'for dusting',
  'for the work surface',
  'for rolling out',
])
const toTastePhrases = buildPhrasesRegex(['for serving', 'to serve', 'for garnish', 'to garnish', 'for garnishing', 'for sprinkling', 'for finishing', 'to finish'])

/**
 * A line's scale mode: its note says what the line is for (butter for greasing is fixed, parsley for garnish is to taste), over its
 * food's mode. "more" or "extra" in the note keeps the food's mode, and when both lists match fixed wins.
 */
export function resolveScaleMode(foodMode: ScaleMode, note: string | null | undefined): ScaleMode {
  if (!note || note.trim() === '') return foodMode
  const text = note.toLowerCase()
  if (more.test(text)) return foodMode
  if (fixedPhrases.test(text)) return 'fixed'
  return toTastePhrases.test(text) ? 'toTaste' : foodMode
}
