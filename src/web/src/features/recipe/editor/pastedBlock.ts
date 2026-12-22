import { parseIngredientLine } from '@/kitchen'

export interface PastedGroup {
  name: string
  lines: string[]
}

export interface PastedBlock {
  /** The lines before the first heading. */
  lines: string[]
  groups: PastedGroup[]
  /** Lines and headings together. */
  rows: number
}

const marker = /^(?:[-*•–▢□]|\[[ xX]\])\s+/
const markdownHeading = /^#{1,6}\s+(.+)$/
const trailingColon = /\s*:$/

const startsWithQuantity = (text: string) => parseIngredientLine(text).quantity !== undefined || /^\d/.test(text)

function isWrittenInCapitals(text: string) {
  const letters = text.match(/\p{L}/gu)?.length ?? 0
  return letters >= 2 && text === text.toUpperCase() && text !== text.toLowerCase()
}

function parseHeadingName(text: string): string | null {
  const markdown = markdownHeading.exec(text)
  if (markdown) return markdown[1]!.replace(trailingColon, '').trim() || null
  if (startsWithQuantity(text)) return null
  if (text.endsWith(':')) return text.replace(trailingColon, '').trim() || null
  return isWrittenInCapitals(text) ? text : null
}

export function readPastedBlock(clipboard: string): PastedBlock {
  const block: PastedBlock = { lines: [], groups: [], rows: 0 }
  for (const raw of clipboard.split(/\r\n|\n|\r/)) {
    const text = raw.trim().replace(marker, '').trim()
    if (text === '') continue
    block.rows++
    const name = parseHeadingName(text)
    if (name !== null) block.groups.push({ name, lines: [] })
    else (block.groups[block.groups.length - 1]?.lines ?? block.lines).push(text)
  }
  return block
}
