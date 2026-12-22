import type { Mention } from '@/ui/mention'

/** A span of a step's text, in UTF-16 code units, that stands for one ingredient line draft. */
export interface LinkSpan {
  lineKey: string
  start: number
  length: number
}

/** The old text from `start` for `removed` units was replaced by `inserted` units. */
export interface TextEdit {
  start: number
  removed: number
  inserted: number
}

export function findEdit(before: string, after: string): TextEdit | null {
  if (before === after) return null
  const shortest = Math.min(before.length, after.length)
  let prefix = 0
  while (prefix < shortest && before[prefix] === after[prefix]) prefix++
  let suffix = 0
  while (suffix < shortest - prefix && before[before.length - 1 - suffix] === after[after.length - 1 - suffix]) suffix++
  return { start: prefix, removed: before.length - prefix - suffix, inserted: after.length - prefix - suffix }
}

const compareByStart = (a: LinkSpan, b: LinkSpan) => a.start - b.start

/** Links after an edit: those before it shift, those after it stay, those it touches are dropped. */
export function shiftLinks(links: LinkSpan[], edit: TextEdit): LinkSpan[] {
  const end = edit.start + edit.removed
  const delta = edit.inserted - edit.removed
  const kept: LinkSpan[] = []
  for (const link of links) {
    if (end <= link.start) kept.push({ ...link, start: link.start + delta })
    else if (edit.start >= link.start + link.length) kept.push({ ...link })
  }
  return kept.sort(compareByStart)
}

export function relink(links: LinkSpan[], before: string, after: string): LinkSpan[] {
  const edit = findEdit(before, after)
  return edit ? shiftLinks(links, edit) : links
}

/** The text with the mention replaced by `insert`, the other links moved to match, and where the caret goes. */
export function replaceMention(text: string, mention: Mention, insert: string, links: LinkSpan[]) {
  return {
    text: text.slice(0, mention.start) + insert + text.slice(mention.end),
    caret: mention.start + insert.length,
    links: shiftLinks(links, { start: mention.start, removed: mention.end - mention.start, inserted: insert.length }),
    inserted: { start: mention.start, length: insert.length },
  }
}
