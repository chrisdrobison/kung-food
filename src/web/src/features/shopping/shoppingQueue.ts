import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import type { TypedAmount } from './shoppingAmountText'

export type ShoppingChange =
  | { kind: 'check'; itemId: string; checked: boolean }
  | { kind: 'add'; itemId: string; text: string }
  | { kind: 'delete'; itemId: string }
  /** No amount goes back to what the list works out. */
  | { kind: 'amount'; itemId: string; amount: TypedAmount | null }

/** A change waiting to be sent: `seq` orders it and `label` names it for the member if the server refuses it. */
export type QueuedShoppingChange = ShoppingChange & { seq: number; label: string }

/** An id for an item made on this device; getRandomValues works on a page served over plain http, randomUUID does not. */
export function createItemId() {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6]! & 0x0f) | 0x40
  bytes[8] = (bytes[8]! & 0x3f) | 0x80
  const hex = [...bytes].map((byte) => byte.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}

const listItems = (list: ShoppingListDetail) => list.aisles.flatMap((aisle) => aisle.items)

/** What the member would call the change: `Adding "limes"`, `Ticking "Lemon"`. */
export function describeChangeLabel(change: ShoppingChange, list: ShoppingListDetail | null): string {
  if (change.kind === 'add') return `Adding "${change.text}"`
  const name = list ? listItems(list).find((item) => item.id === change.itemId)?.text : undefined
  const subject = name ? `"${name}"` : 'an item'
  if (change.kind === 'delete') return `Deleting ${subject}`
  if (change.kind === 'amount') return `Changing the amount of ${subject}`
  return change.checked ? `Ticking ${subject}` : `Unticking ${subject}`
}

/**
 * The queue with the change added. A later tick or amount of an item replaces an earlier one that is not being sent; deleting an item whose add
 * is still waiting removes everything waiting for it. An entry being sent (`sending`) is never removed.
 */
export function enqueue(queue: QueuedShoppingChange[], change: ShoppingChange, label: string, seq: number, sending: number | null): QueuedShoppingChange[] {
  const canReplaceEntry = (entry: QueuedShoppingChange) => entry.seq !== sending
  if (change.kind === 'delete') {
    const adding = queue.some((entry) => entry.kind === 'add' && entry.itemId === change.itemId && canReplaceEntry(entry))
    const rest = queue.filter((entry) => !(entry.itemId === change.itemId && canReplaceEntry(entry) && (adding || entry.kind === 'check' || entry.kind === 'amount')))
    return adding ? rest : [...rest, { ...change, seq, label }]
  }
  if (change.kind === 'check' || change.kind === 'amount')
    return [
      ...queue.filter((entry) => !(entry.kind === change.kind && entry.itemId === change.itemId && canReplaceEntry(entry))),
      { ...change, seq, label },
    ]
  return [...queue, { ...change, seq, label }]
}

const createProvisionalItem = (itemId: string, text: string): ShoppingItemDetail => ({
  id: itemId,
  text,
  checked: false,
  amount: { parts: [], estimate: false },
  contributions: [{ id: itemId, lineText: text, scale: { numerator: 1, denominator: 1 } }],
})

const changeListItem = (list: ShoppingListDetail, itemId: string, change: (item: ShoppingItemDetail) => ShoppingItemDetail): ShoppingListDetail => ({
  ...list,
  aisles: list.aisles.map((aisle) => ({ ...aisle, items: aisle.items.map((item) => (item.id === itemId ? change(item) : item)) })),
})

/** The item with the amount a member gave, keeping what the list worked out as `needed`; with none, that is its amount again. */
function changeItemAmount(item: ShoppingItemDetail, amount: TypedAmount | null): ShoppingItemDetail {
  const { needed, ...rest } = item
  if (!amount) return { ...rest, amount: needed ?? item.amount }
  return { ...rest, amount: { parts: [amount], estimate: false }, needed: needed ?? item.amount }
}

/** The list with the change made, as the device shows it before the server has been told. Making it twice changes nothing more. */
export function applyChange(list: ShoppingListDetail, change: ShoppingChange): ShoppingListDetail {
  if (change.kind === 'check') return changeListItem(list, change.itemId, (item) => ({ ...item, checked: change.checked }))
  if (change.kind === 'amount') return changeListItem(list, change.itemId, (item) => changeItemAmount(item, change.amount))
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
  if (listItems(list).some((item) => item.id === change.itemId)) return list
  const item = createProvisionalItem(change.itemId, change.text)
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

export const applyQueue = (list: ShoppingListDetail, queue: QueuedShoppingChange[]) => queue.reduce<ShoppingListDetail>(applyChange, list)
