import type { RecipeListItem } from '@/api'

export const TAG_MAX_LENGTH = 40
export const TAGS_MAX = 20
export const TAG_FILTER_MAX = 10
export const SUGGESTIONS_MAX = 8
export const TAGS_SHOWN = 12

export interface TagCount {
  label: string
  count: number
}

/** A typed label as the API keeps it: control characters dropped, whitespace trimmed and collapsed to single spaces. */
export const cleanTag = (typed: string) =>
  typed
    .replace(/[\u0000-\u0008\u000e-\u001f\u007f]/g, '')
    .trim()
    .replace(/\s+/g, ' ')

/** What makes two labels one tag: lower case and no accents. The server compares by the same rule. */
export const buildTagKey = (label: string) =>
  cleanTag(label)
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '')
    .normalize('NFC')
    .toLowerCase()

export interface AddedTags {
  tags: string[]
  added: string[]
  repeated: string[]
  tooLong: string[]
  overflow: string[]
}

/** The tags after adding what was typed or pasted, split at commas and line breaks. A label already there, too long, or past the limit is left out and named. */
export function addTags(current: readonly string[], typed: string): AddedTags {
  const result: AddedTags = { tags: [...current], added: [], repeated: [], tooLong: [], overflow: [] }
  const keys = new Set(current.map(buildTagKey))
  for (const piece of typed.split(/[,\n\r]/)) {
    const label = cleanTag(piece)
    if (!label) continue
    if (label.length > TAG_MAX_LENGTH) result.tooLong.push(label)
    else if (keys.has(buildTagKey(label))) result.repeated.push(label)
    else if (result.tags.length >= TAGS_MAX) result.overflow.push(label)
    else {
      keys.add(buildTagKey(label))
      result.tags.push(label)
      result.added.push(label)
    }
  }
  return result
}

const joinWords = (labels: readonly string[]) =>
  labels.length < 3 ? labels.join(' and ') : `${labels.slice(0, -1).join(', ')} and ${labels[labels.length - 1]}`

/** The quiet sentence for what adding did, or an empty string when it went as typed. */
export function addNotice(result: AddedTags): string {
  const parts: string[] = []
  if (result.repeated.length > 0)
    parts.push(`${joinWords(result.repeated.map((label) => `"${label}"`))} ${result.repeated.length === 1 ? 'is' : 'are'} already ${result.repeated.length === 1 ? 'a tag' : 'tags'}.`)
  if (result.tooLong.length > 0) parts.push(`A tag can be ${TAG_MAX_LENGTH} characters or fewer.`)
  if (result.overflow.length > 0) parts.push(`A recipe can have ${TAGS_MAX} tags.`)
  if (parts.length === 0 && result.added.length > 0)
    return `Added ${result.added.length === 1 ? 'tag' : 'tags'} ${joinWords(result.added)}.`
  return parts.join(' ')
}

/** The household's tags that start with, or else contain, what is typed; the ones the recipe has are left out. */
export function suggestTags(household: readonly TagCount[], typed: string, current: readonly string[]): string[] {
  const wanted = buildTagKey(typed)
  if (!wanted) return []
  const have = new Set(current.map(buildTagKey))
  const starts: string[] = []
  const contains: string[] = []
  for (const { label } of household) {
    const key = buildTagKey(label)
    if (have.has(key)) continue
    if (key.startsWith(wanted)) starts.push(label)
    else if (key.includes(wanted)) contains.push(label)
  }
  return [...starts, ...contains].slice(0, SUGGESTIONS_MAX)
}

const compareByLabel = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' }) || (a < b ? -1 : a > b ? 1 : 0)

/** The tags in use on the listed recipes, most used first; each shows the spelling of its newest recipe. For when the server cannot be asked. */
export function countTags(list: readonly RecipeListItem[]): TagCount[] {
  const found = new Map<string, { label: string; createdAt: string; count: number }>()
  for (const item of list)
    for (const label of item.tags ?? []) {
      const key = buildTagKey(label)
      const seen = found.get(key)
      if (!seen) found.set(key, { label, createdAt: item.createdAt, count: 1 })
      else {
        seen.count += 1
        if (item.createdAt > seen.createdAt) Object.assign(seen, { label, createdAt: item.createdAt })
      }
    }
  return [...found.values()].map(({ label, count }) => ({ label, count })).sort((a, b) => b.count - a.count || compareByLabel(a.label, b.label))
}

/** Whether the tags hold every one of the keys. */
export const hasEveryTag = (tags: readonly string[] | undefined, keys: readonly string[]) => {
  const held = new Set((tags ?? []).map(buildTagKey))
  return keys.every((key) => held.has(key))
}

/** The tags the address asks for: `tag` repeated, cleaned, without repeats, at most as many as the API allows. */
export function parseTagsFromAddress(value: unknown): string[] {
  const asked = Array.isArray(value) ? value : [value]
  const seen = new Set<string>()
  const labels: string[] = []
  for (const entry of asked) {
    if (typeof entry !== 'string') continue
    const label = cleanTag(entry)
    if (!label || label.length > TAG_MAX_LENGTH || seen.has(buildTagKey(label))) continue
    seen.add(buildTagKey(label))
    labels.push(label)
  }
  return labels.slice(0, TAG_FILTER_MAX)
}

/** The tags after the one with this key becomes `to`, as the server does it: in place, and a recipe that has the new tag already keeps that one. */
export function renameTagIn(tags: readonly string[] | null | undefined, fromKey: string, to: string): string[] {
  const held = tags ?? []
  const toKey = buildTagKey(to)
  const merged = toKey !== fromKey && held.some((tag) => buildTagKey(tag) === toKey)
  return held.flatMap((tag) => (buildTagKey(tag) !== fromKey ? [tag] : merged ? [] : [to]))
}

/** Why a new name cannot be sent, or null. */
export function getTagNameRefusal(typed: string): string | null {
  const name = cleanTag(typed)
  if (!name) return 'Give the tag a name.'
  if (name.length > TAG_MAX_LENGTH) return `A tag can be ${TAG_MAX_LENGTH} characters or fewer.`
  if (name.includes(',')) return 'A tag cannot have a comma.'
  return null
}

/** "a", "a and b", "a, b and c". */
export const listWords = joinWords
