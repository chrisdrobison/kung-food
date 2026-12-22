export interface Mention {
  start: number
  end: number
  query: string
}

export interface MentionOption {
  id: string
  label: string
  detail: string
}

/** The `@query` that ends at the caret, when the `@` starts the text or follows a space. */
export function findMentionAt(text: string, caret: number): Mention | null {
  let at = caret - 1
  while (at >= 0 && text[at] !== '@') {
    if (/\s/.test(text[at]!)) return null
    at--
  }
  if (at < 0) return null
  if (at > 0 && !/\s/.test(text[at - 1]!)) return null
  return { start: at, end: caret, query: text.slice(at + 1, caret) }
}

export function filterMentionOptions<T extends MentionOption>(options: T[], query: string): T[] {
  const wanted = query.trim().toLowerCase()
  if (wanted === '') return options
  const rank = (option: T) => {
    const label = option.label.toLowerCase()
    if (label.startsWith(wanted)) return 0
    if (label.includes(wanted)) return 1
    return option.detail.toLowerCase().includes(wanted) ? 2 : -1
  }
  return options
    .map((option) => ({ option, rank: rank(option) }))
    .filter((entry) => entry.rank >= 0)
    .sort((a, b) => a.rank - b.rank)
    .map((entry) => entry.option)
}
