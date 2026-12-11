import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'

export type Change =
  { kind: 'check'; itemId: string; checked: boolean } | { kind: 'add'; itemId: string; text: string } | { kind: 'delete'; itemId: string }

/** A change waiting to be sent: `seq` orders it and `label` names it for the member if the server refuses it. */
export type Queued = Change & { seq: number; label: string }

/** An id for an item made on this device; getRandomValues works on a page served over plain http, randomUUID does not. */
export function newItemId() {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6]! & 0x0f) | 0x40
  bytes[8] = (bytes[8]! & 0x3f) | 0x80
  const hex = [...bytes].map((byte) => byte.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}

const itemsOf = (list: ShoppingListDetail) => list.aisles.flatMap((aisle) => aisle.items)

/** What the member would call the change: `Adding "limes"`, `Ticking "Lemon"`. */
export function labelOf(change: Change, list: ShoppingListDetail | null): string {
  if (change.kind === 'add') return `Adding "${change.text}"`
  const name = list ? itemsOf(list).find((item) => item.id === change.itemId)?.text : undefined
  const subject = name ? `"${name}"` : 'an item'
  if (change.kind === 'delete') return `Deleting ${subject}`
  return change.checked ? `Ticking ${subject}` : `Unticking ${subject}`
}

/**
 * The queue with the change added. A later tick of an item replaces an earlier one that is not being sent; deleting an item whose add
 * is still waiting removes everything waiting for it. An entry being sent (`sending`) is never removed.
 */
export function enqueue(queue: Queued[], change: Change, label: string, seq: number, sending: number | null): Queued[] {
  const free = (entry: Queued) => entry.seq !== sending
  if (change.kind === 'delete') {
    const adding = queue.some((entry) => entry.kind === 'add' && entry.itemId === change.itemId && free(entry))
    const rest = queue.filter((entry) => !(entry.itemId === change.itemId && free(entry) && (adding || entry.kind === 'check')))
    return adding ? rest : [...rest, { ...change, seq, label }]
  }
  if (change.kind === 'check')
    return [
      ...queue.filter((entry) => !(entry.kind === 'check' && entry.itemId === change.itemId && free(entry))),
      { ...change, seq, label },
    ]
  return [...queue, { ...change, seq, label }]
}

const provisional = (itemId: string, text: string): ShoppingItemDetail => ({
  id: itemId,
  text,
  checked: false,
  amount: { parts: [], estimate: false },
  contributions: [{ id: itemId, lineText: text, scale: { numerator: 1, denominator: 1 } }],
})

/** The list with the change made, as the device shows it before the server has been told. Making it twice changes nothing more. */
export function applyChange(list: ShoppingListDetail, change: Change): ShoppingListDetail {
  if (change.kind === 'check')
    return {
      ...list,
      aisles: list.aisles.map((aisle) => ({
        ...aisle,
        items: aisle.items.map((item) => (item.id === change.itemId ? { ...item, checked: change.checked } : item)),
      })),
    }
  if (change.kind === 'delete')
    return {
      ...list,
      aisles: list.aisles
        .map((aisle) => ({
          ...aisle,
          items: aisle.items.filter((item) => item.id !== change.itemId),
        }))
        .filter((aisle) => aisle.items.length > 0),
    }
  if (itemsOf(list).some((item) => item.id === change.itemId)) return list
  const item = provisional(change.itemId, change.text)
  const other = list.aisles.findIndex((aisle) => !aisle.aisle)
  if (other < 0) return { ...list, aisles: [...list.aisles, { items: [item] }] }
  const items = list.aisles[other]!.items
  const at = items.findLastIndex((held) => !held.checked) + 1
  return {
    ...list,
    aisles: list.aisles.map((aisle, index) =>
      index === other ? { ...aisle, items: [...items.slice(0, at), item, ...items.slice(at)] } : aisle,
    ),
  }
}

export const applyQueue = (list: ShoppingListDetail, queue: Queued[]) => queue.reduce<ShoppingListDetail>(applyChange, list)
