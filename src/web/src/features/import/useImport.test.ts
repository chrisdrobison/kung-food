import { effectScope, type EffectScope } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiProblem, type ImportDetail, type ImportState } from '@/api'
import { useImport } from './useImport'

const detail = (state: ImportState): ImportDetail => ({
  id: 'import-1',
  url: 'https://recipes.example/pie',
  state,
  startedBy: 'account',
  startedAt: '2026-12-08T10:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  duplicates: [],
})

let scope: EffectScope | undefined

function watching(answers: Array<ImportDetail | Error>, options: { intervalMs?: number; giveUpMs?: number } = {}) {
  const load = vi.fn(async () => {
    const next = answers.length > 1 ? answers.shift()! : answers[0]!
    if (next instanceof Error) throw next
    return next
  })
  scope = effectScope()
  const watched = scope.run(() => useImport('import-1', { load, intervalMs: 1000, giveUpMs: 5000, ...options }))!
  return { ...watched, load }
}

beforeEach(() => {
  vi.useFakeTimers()
})

afterEach(() => {
  scope?.stop()
  scope = undefined
  vi.useRealTimers()
})

describe('reading an import until it settles', () => {
  it('reads again after the interval while the import is queued or fetched, and stops once it is drafted', async () => {
    const { load, phase } = watching([detail('Queued'), detail('Fetched'), detail('Drafted')])

    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('progress')
    expect(load).toHaveBeenCalledTimes(1)

    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)
    expect(phase.value).toBe('progress')

    await vi.advanceTimersByTimeAsync(1000)
    expect(phase.value).toBe('drafted')

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(3)
  })

  it.each([
    ['Failed', 'failed'],
    ['Saved', 'saved'],
    ['Drafted', 'drafted'],
  ] as const)('does not read again once the state is %s', async (state, phase) => {
    const watched = watching([detail(state)])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(watched.phase.value).toBe(phase)
    expect(watched.load).toHaveBeenCalledTimes(1)
  })

  it('stops reading when the page is left', async () => {
    const { load } = watching([detail('Queued')])
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)

    scope!.stop()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(2)
  })

  it('gives up after a bounded time with the import still running, and reads again when asked', async () => {
    const { load, phase, retry } = watching([detail('Queued')])

    await vi.advanceTimersByTimeAsync(5000)
    expect(phase.value).toBe('timedOut')
    const reads = load.mock.calls.length
    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(reads)

    void retry()
    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('progress')
    expect(load).toHaveBeenCalledTimes(reads + 1)
  })

  it('says the import is not there when the server does not know it, and does not keep reading', async () => {
    const { load, phase } = watching([new ApiProblem(404, { title: 'No such import', detail: 'There is no import with that id in this household.' })])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('notFound')
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('says the server is out of reach when the request cannot be made', async () => {
    const { phase } = watching([new TypeError('Failed to fetch')])

    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('unreachable')
  })

  it('shows the problem the server gave for any other refusal', async () => {
    const { phase, failure } = watching([new ApiProblem(500, { title: 'Broken', detail: 'Something went wrong. Try again.' })])

    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('error')
    expect(failure.value?.message).toBe('Something went wrong. Try again.')
  })

  it('carries on from a failed read when asked to try again', async () => {
    const { phase, retry } = watching([new TypeError('Failed to fetch'), detail('Drafted')])
    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('unreachable')

    void retry()
    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('drafted')
  })

  it('shows the choice for a document that waits and reads again only while a chosen recipe is being read', async () => {
    const child = (state: ImportState) => ({
      id: 'child-1',
      kind: 'File' as const,
      state,
      name: 'Pear Tart',
      startedAt: '2026-12-08T10:00:00Z',
      failure: null,
      parentId: 'import-1',
      partIndex: 1,
      recipeId: null,
    })
    const waiting = (state: ImportState) => ({ ...detail('NeedsChoice'), children: [child(state)] })
    const { load, phase } = watching([waiting('Queued'), waiting('Drafted')])

    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('choose')
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)
    expect(phase.value).toBe('choose')

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(2)
  })

  it('does not read again a document that waits with nothing chosen', async () => {
    const { load, phase } = watching([{ ...detail('NeedsChoice'), children: [] }])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('choose')
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('says an import was discarded and does not read again', async () => {
    const { load, phase } = watching([detail('Discarded')])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('discarded')
    expect(load).toHaveBeenCalledTimes(1)
  })
})

describe('reading a drafted import while its page photo is being copied', () => {
  const drafted = (image: ImportDetail['image']): ImportDetail => ({ ...detail('Drafted'), image })
  const fetching = { state: 'Fetching', width: 0, height: 0, version: '', failureReason: null } as const
  const kept = { state: 'Kept', width: 1200, height: 800, version: 'v', failureReason: null } as const

  it('keeps the draft on screen, reads again until the photo settles and then stops', async () => {
    const { load, phase, detail: read, searching } = watching([drafted(fetching), drafted(fetching), drafted(kept)])

    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(true)

    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)
    expect(phase.value).toBe('drafted')

    await vi.advanceTimersByTimeAsync(1000)
    expect(read.value?.image?.state).toBe('Kept')
    expect(searching.value).toBe(false)

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(3)
  })

  it('does not read again for a draft with no photo or a failed one', async () => {
    const none = watching([drafted(undefined)])
    await vi.advanceTimersByTimeAsync(10_000)
    expect(none.load).toHaveBeenCalledTimes(1)
    scope?.stop()

    const failed = watching([drafted({ state: 'Failed', width: 0, height: 0, version: '', failureReason: 'x' })])
    await vi.advanceTimersByTimeAsync(10_000)
    expect(failed.load).toHaveBeenCalledTimes(1)
  })

  it('gives the wait up after the limit without turning the draft into a timeout', async () => {
    const { load, phase, searching } = watching([drafted(fetching)], { giveUpMs: 3000 })

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(false)
    expect(load.mock.calls.length).toBeLessThanOrEqual(5)
  })

  it('stops reading when the page is left', async () => {
    const { load } = watching([drafted(fetching)])
    await vi.advanceTimersByTimeAsync(0)
    scope?.stop()

    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(1)
  })
})
