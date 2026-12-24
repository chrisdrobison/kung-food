import { describe, expect, it } from 'vitest'
import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { applyChange, applyQueue, enqueue, describeChangeLabel, createItemId, type ShoppingChange, type QueuedShoppingChange } from './shoppingQueue'

const makeItem = (id: string, text: string, checked = false): ShoppingItemDetail => ({
  id,
  text,
  checked,
  amount: { parts: [], estimate: false },
  contributions: [{ id: `${id}-c`, lineText: text, scale: { numerator: 1, denominator: 1 } }],
})
const makeList = (...aisles: ShoppingListDetail['aisles']): ShoppingListDetail => ({ aisles, version: 4 })
const names = (shown: ShoppingListDetail) => shown.aisles.flatMap((aisle) => aisle.items.map((held) => held.text))

let seq = 0
const queued = (queue: QueuedShoppingChange[], change: ShoppingChange, sending: number | null = null) => enqueue(queue, change, 'label', ++seq, sending)
const kinds = (queue: QueuedShoppingChange[]) => queue.map((entry) => `${entry.kind}:${entry.itemId}`)

describe('the queue of changes waiting to be sent', () => {
  it('keeps changes in the order they were made', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'add', itemId: 'a', text: 'limes' })
    queue = queued(queue, { kind: 'check', itemId: 'b', checked: true })
    queue = queued(queue, { kind: 'delete', itemId: 'c' })

    expect(kinds(queue)).toEqual(['add:a', 'check:b', 'delete:c'])
  })

  it('keeps only the last tick of an item', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'check', itemId: 'a', checked: true })
    queue = queued(queue, { kind: 'check', itemId: 'b', checked: true })
    queue = queued(queue, { kind: 'check', itemId: 'a', checked: false })

    expect(queue.map((entry) => entry.kind === 'check' && [entry.itemId, entry.checked])).toEqual([
      ['b', true],
      ['a', false],
    ])
  })

  it('removes an add and everything waiting for the item when the item is deleted before it was sent', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'add', itemId: 'a', text: 'limes' })
    queue = queued(queue, { kind: 'check', itemId: 'a', checked: true })
    queue = queued(queue, { kind: 'check', itemId: 'b', checked: true })
    queue = queued(queue, { kind: 'delete', itemId: 'a' })

    expect(kinds(queue)).toEqual(['check:b'])
  })

  it('drops the ticks of an item that is deleted, and still sends the delete', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'check', itemId: 'a', checked: true })
    queue = queued(queue, { kind: 'delete', itemId: 'a' })

    expect(kinds(queue)).toEqual(['delete:a'])
  })

  it('never removes a change that is being sent: the delete waits behind its add', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'add', itemId: 'a', text: 'limes' })
    const sending = queue[0]!.seq
    queue = queued(queue, { kind: 'delete', itemId: 'a' }, sending)

    expect(kinds(queue)).toEqual(['add:a', 'delete:a'])
  })
})

describe('a changed amount waiting to be sent', () => {
  const pound = { quantity: { numerator: 1, denominator: 1 }, unit: 'lb' }
  const half = { parts: [{ quantity: { numerator: 1, denominator: 2 }, unit: 'lb' }], estimate: true }
  const base = makeList({ items: [{ ...makeItem('cream', 'Sour cream'), amount: half }] })
  const readItem = (shown: ShoppingListDetail) => shown.aisles[0]!.items[0]!

  it('keeps only the last amount of an item, beside its tick', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'amount', itemId: 'a', amount: pound })
    queue = queued(queue, { kind: 'check', itemId: 'a', checked: true })
    queue = queued(queue, { kind: 'amount', itemId: 'a', amount: null })

    expect(queue.map((entry) => (entry.kind === 'amount' ? entry.amount : entry.kind))).toEqual(['check', null])
  })

  it('drops the amount of an item that is deleted', () => {
    let queue: QueuedShoppingChange[] = []
    queue = queued(queue, { kind: 'amount', itemId: 'a', amount: pound })
    queue = queued(queue, { kind: 'delete', itemId: 'a' })

    expect(kinds(queue)).toEqual(['delete:a'])
  })

  it('shows the amount given, keeping what was needed however often it is made', () => {
    const change: ShoppingChange = { kind: 'amount', itemId: 'cream', amount: pound }
    const item = readItem(applyChange(applyChange(base, change), change))

    expect(item.amount).toEqual({ parts: [pound], estimate: false })
    expect(item.needed).toEqual(half)
  })

  it('goes back to what was needed when the amount is cleared', () => {
    const changed = applyChange(base, { kind: 'amount', itemId: 'cream', amount: pound })
    expect(readItem(changed).amount.parts).toEqual([pound])
    const item = readItem(applyChange(changed, { kind: 'amount', itemId: 'cream', amount: null }))

    expect(item.amount).toEqual(half)
    expect(item).not.toHaveProperty('needed')
  })

  it('names the change', () => {
    expect(describeChangeLabel({ kind: 'amount', itemId: 'cream', amount: pound }, base)).toBe('Changing the amount of "Sour cream"')
  })
})

describe('showing a change before the server knows', () => {
  const base = makeList({ aisle: 'Produce', items: [makeItem('lemon', 'Lemon'), makeItem('lime', 'Lime', true)] })

  it('ticks and unticks an item', () => {
    expect(applyChange(base, { kind: 'check', itemId: 'lemon', checked: true }).aisles[0]!.items[0]!.checked).toBe(true)
  })

  it('removes an item and the aisle it leaves empty', () => {
    const shown = applyChange(applyChange(base, { kind: 'delete', itemId: 'lemon' }), { kind: 'delete', itemId: 'lime' })

    expect(shown.aisles).toEqual([])
  })

  it('puts a new item among the unchecked ones of the group with no aisle, or makes the group', () => {
    const withOther = makeList({ items: [makeItem('a', 'Alpha'), makeItem('z', 'Zed', true)] })

    expect(names(applyChange(withOther, { kind: 'add', itemId: 'n', text: 'limes' }))).toEqual(['Alpha', 'limes', 'Zed'])
    const made = applyChange(base, { kind: 'add', itemId: 'n', text: 'limes' })
    expect(made.aisles.map((aisle) => aisle.aisle ?? null)).toEqual(['Produce', null])
    expect(made.aisles[1]!.items[0]).toMatchObject({ id: 'n', text: 'limes', checked: false })
  })

  it('does the same thing the second time', () => {
    const changes: ShoppingChange[] = [
      { kind: 'add', itemId: 'n', text: 'limes' },
      { kind: 'check', itemId: 'lemon', checked: true },
      { kind: 'delete', itemId: 'lime' },
    ]
    const once = applyQueue(
      base,
      changes.map((change, at) => ({ ...change, seq: at, label: '' })),
    )

    expect(
      applyQueue(
        once,
        changes.map((change, at) => ({ ...change, seq: at, label: '' })),
      ),
    ).toEqual(once)
  })

  it('keeps the version the server gave', () => {
    expect(applyChange(base, { kind: 'add', itemId: 'n', text: 'limes' }).version).toBe(4)
  })
})

describe('naming a change', () => {
  const held = makeList({ items: [makeItem('a', 'Lemon')] })

  it('says what was asked, by the item name', () => {
    expect(describeChangeLabel({ kind: 'add', itemId: 'n', text: 'limes' }, held)).toBe('Adding "limes"')
    expect(describeChangeLabel({ kind: 'check', itemId: 'a', checked: true }, held)).toBe('Ticking "Lemon"')
    expect(describeChangeLabel({ kind: 'check', itemId: 'a', checked: false }, held)).toBe('Unticking "Lemon"')
    expect(describeChangeLabel({ kind: 'delete', itemId: 'a' }, held)).toBe('Deleting "Lemon"')
    expect(describeChangeLabel({ kind: 'delete', itemId: 'gone' }, held)).toBe('Deleting an item')
  })
})

describe('an id made on the device', () => {
  it('is a GUID and differs each time', () => {
    const id = createItemId()

    expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
    expect(createItemId()).not.toBe(id)
  })
})
