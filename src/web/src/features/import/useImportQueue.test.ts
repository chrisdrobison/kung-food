import { effectScope, type EffectScope } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportListItem, ImportState } from '@/api'
import { groupQueue, getStateLabel, useImportQueue } from './useImportQueue'

const item = (id: string, state: ImportState, over: Partial<ImportListItem> = {}): ImportListItem => ({
  id,
  kind: 'File',
  state,
  name: `Import ${id}`,
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  parentId: null,
  partIndex: null,
  recipeId: null,
  ...over,
})

let scope: EffectScope | undefined
let hidden = false

function watching(answers: Array<ImportListItem[] | Error>) {
  const load = vi.fn(async () => {
    const next = answers.length > 1 ? answers.shift()! : answers[0]!
    if (next instanceof Error) throw next
    return next
  })
  scope = effectScope()
  const watched = scope.run(() => useImportQueue({ load, intervalMs: 1000, hidden: () => hidden }))!
  return { ...watched, load }
}

beforeEach(() => {
  vi.useFakeTimers()
  hidden = false
})

afterEach(() => {
  scope?.stop()
  scope = undefined
  vi.useRealTimers()
})

describe('grouping the queue', () => {
  it('puts chosen recipes under their document in the order of the document, and leaves a recipe whose document is not listed on its own', () => {
    const entries = groupQueue([
      item('b', 'Drafted', { parentId: 'doc', partIndex: 2 }),
      item('doc', 'NeedsChoice'),
      item('a', 'Fetched', { parentId: 'doc', partIndex: 0 }),
      item('orphan', 'Failed', { parentId: 'gone', partIndex: 1 }),
      item('single', 'Drafted'),
    ])

    expect(entries.map((entry) => entry.item.id)).toEqual(['doc', 'orphan', 'single'])
    expect(entries[0]!.children.map((child) => child.id)).toEqual(['a', 'b'])
    expect(entries[1]!.children).toEqual([])
  })

  it('names each state for a member', () => {
    expect(getStateLabel('Queued')).toBe('Being read')
    expect(getStateLabel('Fetched')).toBe('Being read')
    expect(getStateLabel('NeedsChoice')).toBe('Waiting for you to choose recipes')
    expect(getStateLabel('Drafted')).toBe('Ready to review')
    expect(getStateLabel('Failed')).toBe('Did not work')
  })
})

describe('reading the queue while something is being read', () => {
  it('reads again after the interval while an item is being read and stops once none is', async () => {
    const { load, entries } = watching([[item('a', 'Queued')], [item('a', 'Fetched')], [item('a', 'Drafted')]])

    await vi.advanceTimersByTimeAsync(0)
    expect(load).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(3)
    expect(entries.value[0]!.item.state).toBe('Drafted')

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(3)
  })

  it('does not poll a queue that only waits for people', async () => {
    const { load } = watching([[item('a', 'NeedsChoice'), item('b', 'Drafted'), item('c', 'Failed')]])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(1)
  })

  it('stops reading when the page is left', async () => {
    const { load } = watching([[item('a', 'Queued')]])
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)

    scope!.stop()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(2)
  })

  it('does not read while the page is hidden and reads at once when it is shown again', async () => {
    const { load } = watching([[item('a', 'Queued')]])
    await vi.advanceTimersByTimeAsync(0)
    expect(load).toHaveBeenCalledTimes(1)

    hidden = true
    document.dispatchEvent(new Event('visibilitychange'))
    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(1)

    hidden = false
    document.dispatchEvent(new Event('visibilitychange'))
    await vi.advanceTimersByTimeAsync(0)
    expect(load).toHaveBeenCalledTimes(2)
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(3)
  })

  it('keeps the failure and what was listed before when a read fails, and does not keep reading', async () => {
    const { load, failure, items } = watching([[item('a', 'Queued')], new TypeError('Failed to fetch')])

    await vi.advanceTimersByTimeAsync(1000)
    await vi.advanceTimersByTimeAsync(10_000)

    expect(failure.value?.kind).toBe('unreachable')
    expect(items.value).toHaveLength(1)
    expect(load).toHaveBeenCalledTimes(2)
  })
})
