export interface StepTime {
  /** Where the time starts in the step's text, and how long it is. */
  start: number
  length: number
  /** The seconds a timer for it runs: the lower end of a range. */
  seconds: number
  /** The upper end of a range in seconds, otherwise null. */
  upper: number | null
}

const MAX_SECONDS = 24 * 3600
const UNIT_SECONDS = { hour: 3600, minute: 60, second: 1 } as const
type Unit = keyof typeof UNIT_SECONDS

const WORDS = ['one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten', 'eleven', 'twelve']
const FRACTIONS: Record<string, number> = {
  '½': 0.5,
  '¼': 0.25,
  '¾': 0.75,
  '⅓': 1 / 3,
  '⅔': 2 / 3,
  '⅛': 0.125,
}
const FRACTION = '[½¼¾⅓⅔⅛]'

const WORD_NUM = WORDS.join('|')
const NUM_NO_ARTICLE = `(?:\\d+\\s+\\d+/\\d+|\\d+/\\d+|\\d+\\s?${FRACTION}|${FRACTION}|\\d+(?:\\.\\d+)?|${WORD_NUM})`
const NUM = `(?:${NUM_NO_ARTICLE}|an?)`
const UNIT = '(hours?|hrs?|h|minutes?|mins?|seconds?|secs?)(?![\\w])'
const SEP = `(?:\\s*-\\s*|\\s+|(?<=[\\d½¼¾⅓⅔⅛]))`
const LEFT = '(?<![\\w./])'

const createSingleRegex = () => new RegExp(`${LEFT}(${NUM})${SEP}${UNIT}`, 'gi')
const createRangeRegex = () => new RegExp(`${LEFT}(${NUM_NO_ARTICLE})(?:\\s+(?:to|or)\\s+|\\s*[-–—]\\s*)(${NUM_NO_ARTICLE})${SEP}${UNIT}`, 'gi')
const createHalfRegex = () => new RegExp(`${LEFT}(?:an?\\s+)?half(?:\\s+an?|\\s+of\\s+an?)?[\\s-]+(hour|minute)s?(?![\\w])`, 'gi')
const createQuarterRegex = () => new RegExp(`${LEFT}(?:(three)\\s+quarters|(?:an?\\s+)?quarter)\\s+of\\s+an?\\s+hour(?![\\w])`, 'gi')
const createWholeAndHalfRegex = () => new RegExp(`${LEFT}(\\d+|${WORD_NUM}|an?)\\s+(hour|minute)s?\\s+and\\s+a\\s+half(?![\\w])`, 'gi')
const createAndAHalfWholeRegex = () => new RegExp(`${LEFT}(\\d+|${WORD_NUM})\\s+and\\s+a\\s+half\\s+(hour|minute)s?(?![\\w])`, 'gi')
const createContinuationRegex = () => new RegExp(`\\s*,?\\s*(?:and\\s+)?(\\d+|${WORD_NUM})${SEP}${UNIT}`, 'iy')

const parseUnit = (word: string): Unit => {
  const first = word.toLowerCase()[0]
  return first === 'h' ? 'hour' : first === 'm' ? 'minute' : 'second'
}
const isFullWord = (word: string) => /^(hour|minute|second)s?$/i.test(word)

function parseTokenValue(token: string): number {
  const t = token.toLowerCase().trim()
  if (t === 'a' || t === 'an') return 1
  const word = WORDS.indexOf(t)
  if (word >= 0) return word + 1
  let mixed = /^(\d+)\s+(\d+)\/(\d+)$/.exec(t)
  if (mixed) return Number(mixed[1]) + Number(mixed[2]) / Number(mixed[3])
  mixed = /^(\d+)\/(\d+)$/.exec(t)
  if (mixed) return Number(mixed[1]) / Number(mixed[2])
  mixed = new RegExp(`^(\\d*)\\s?(${FRACTION})$`).exec(t)
  if (mixed) return Number(mixed[1] || 0) + FRACTIONS[mixed[2]!]!
  return Number(t)
}

const toSeconds = (token: string, unit: string) => Math.round(parseTokenValue(token) * UNIT_SECONDS[parseUnit(unit)])
const isWithinLimit = (value: number) => Number.isFinite(value) && value > 0 && value <= MAX_SECONDS

/** Words that may follow "a minute" or "an hour" when it is a time and not "a minute amount" or "a second time". */
const AFTER_ARTICLE =
  /^(?:\s*$|\s*[.,;:!?)\]—–-]|\s+(?:or|and|then|until|longer|more|later|before|after|to|while|with|in|on|so|over|each|per|if|when|as|but|at|from|by|than|without|uncovered|covered|stirring|total)\b)/i

interface Candidate extends StepTime {
  priority: number
}

/** Every time written in a step's text, in order: found by code from a fixed set of forms, never guessed. */
export function findStepTimes(text: string): StepTime[] {
  const found: Candidate[] = []
  const add = (index: number, end: number, lower: number, upper: number | null, priority: number) => {
    if (isWithinLimit(lower) && (upper === null || isWithinLimit(upper)))
      found.push({
        start: index,
        length: end - index,
        seconds: lower,
        upper,
        priority,
      })
  }

  for (const m of text.matchAll(createHalfRegex())) add(m.index, m.index + m[0].length, parseUnit(m[1]!) === 'hour' ? 1800 : 30, null, 0)
  for (const m of text.matchAll(createQuarterRegex())) add(m.index, m.index + m[0].length, m[1] ? 2700 : 900, null, 0)
  for (const m of text.matchAll(createWholeAndHalfRegex()))
    add(m.index, m.index + m[0].length, Math.round(parseTokenValue(m[1]!) * 1.5 * UNIT_SECONDS[parseUnit(m[2]!)]), null, 0)
  for (const m of text.matchAll(createAndAHalfWholeRegex()))
    add(m.index, m.index + m[0].length, Math.round((parseTokenValue(m[1]!) + 0.5) * UNIT_SECONDS[parseUnit(m[2]!)]), null, 0)

  for (const m of text.matchAll(createRangeRegex())) {
    const low = toSeconds(m[1]!, m[3]!)
    const high = toSeconds(m[2]!, m[3]!)
    if (low <= high) add(m.index, m.index + m[0].length, low, high, 1)
  }

  for (const m of text.matchAll(createSingleRegex())) {
    const article = /^an?$/i.test(m[1]!)
    if (article && !isFullWord(m[2]!)) continue
    let total = toSeconds(m[1]!, m[2]!)
    let end = m.index + m[0].length
    let rank = UNIT_SECONDS[parseUnit(m[2]!)]
    for (;;) {
      const next = createContinuationRegex()
      next.lastIndex = end
      const part = next.exec(text)
      if (!part || UNIT_SECONDS[parseUnit(part[2]!)] >= rank) break
      total += toSeconds(part[1]!, part[2]!)
      rank = UNIT_SECONDS[parseUnit(part[2]!)]
      end += part[0].length
    }
    if (article && !AFTER_ARTICLE.test(text.slice(end))) continue
    add(m.index, end, total, null, 2)
  }

  found.sort((a, b) => a.start - b.start || a.priority - b.priority || b.length - a.length)
  const kept: StepTime[] = []
  let reached = 0
  for (const { start, length, seconds, upper } of found) {
    if (start < reached) continue
    kept.push({ start, length, seconds, upper })
    reached = start + length
  }
  return kept
}
