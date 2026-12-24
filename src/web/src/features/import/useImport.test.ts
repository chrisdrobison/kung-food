import { effectScope, type EffectScope } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiProblem, type ImportDetail, type ImportState } from '@/api'
import { useImport } from './useImport'

const makeDetail = (state: ImportState): ImportDetail => ({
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

function watchImport(answers: Array<ImportDetail | Error>, options: { intervalMs?: number; giveUpMs?: number } = {}) {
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
    const { load, phase } = watchImport([makeDetail('Queued'), makeDetail('Fetched'), makeDetail('Drafted')])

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
    const watched = watchImport([makeDetail(state)])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(watched.phase.value).toBe(phase)
    expect(watched.load).toHaveBeenCalledTimes(1)
  })

  it('stops reading when the page is left', async () => {
    const { load } = watchImport([makeDetail('Queued')])
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)

    scope!.stop()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(2)
  })

  it('gives up after a bounded time with the import still running, and reads again when asked', async () => {
    const { load, phase, retry } = watchImport([makeDetail('Queued')])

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
    const { load, phase } = watchImport([new ApiProblem(404, { title: 'No such import', detail: 'There is no import with that id in this household.' })])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('notFound')
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('says the server is out of reach when the request cannot be made', async () => {
    const { phase } = watchImport([new TypeError('Failed to fetch')])

    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('unreachable')
  })

  it('shows the problem the server gave for any other refusal', async () => {
    const { phase, failure } = watchImport([new ApiProblem(500, { title: 'Broken', detail: 'Something went wrong. Try again.' })])

    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('error')
    expect(failure.value?.message).toBe('Something went wrong. Try again.')
  })

  it('carries on from a failed read when asked to try again', async () => {
    const { phase, retry } = watchImport([new TypeError('Failed to fetch'), makeDetail('Drafted')])
    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('unreachable')

    void retry()
    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('drafted')
  })

  it('shows the choice for a document that waits and reads again only while a chosen recipe is being read', async () => {
    const makeChild = (state: ImportState) => ({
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
    const makeWaiting = (state: ImportState) => ({ ...makeDetail('NeedsChoice'), children: [makeChild(state)] })
    const { load, phase } = watchImport([makeWaiting('Queued'), makeWaiting('Drafted')])

    await vi.advanceTimersByTimeAsync(0)
    expect(phase.value).toBe('choose')
    await vi.advanceTimersByTimeAsync(1000)
    expect(load).toHaveBeenCalledTimes(2)
    expect(phase.value).toBe('choose')

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(2)
  })

  it('does not read again a document that waits with nothing chosen', async () => {
    const { load, phase } = watchImport([{ ...makeDetail('NeedsChoice'), children: [] }])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('choose')
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('says an import was discarded and does not read again', async () => {
    const { load, phase } = watchImport([makeDetail('Discarded')])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('discarded')
    expect(load).toHaveBeenCalledTimes(1)
  })
})

describe('reading a drafted import while its page photo is being copied', () => {
  const makeDrafted = (image: ImportDetail['image']): ImportDetail => ({ ...makeDetail('Drafted'), image })
  const fetching = { state: 'Fetching', width: 0, height: 0, version: '', failureReason: null } as const
  const kept = { state: 'Kept', width: 1200, height: 800, version: 'v', failureReason: null } as const

  it('keeps the draft on screen, reads again until the photo settles and then stops', async () => {
    const { load, phase, detail: read, searching } = watchImport([makeDrafted(fetching), makeDrafted(fetching), makeDrafted(kept)])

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
    const none = watchImport([makeDrafted(undefined)])
    await vi.advanceTimersByTimeAsync(10_000)
    expect(none.load).toHaveBeenCalledTimes(1)
    scope?.stop()

    const failed = watchImport([makeDrafted({ state: 'Failed', width: 0, height: 0, version: '', failureReason: 'x' })])
    await vi.advanceTimersByTimeAsync(10_000)
    expect(failed.load).toHaveBeenCalledTimes(1)
  })

  it('gives the wait up after the limit without turning the draft into a timeout', async () => {
    const { load, phase, searching } = watchImport([makeDrafted(fetching)], { giveUpMs: 3000 })

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(false)
    expect(load.mock.calls.length).toBeLessThanOrEqual(5)
  })

  it('says a read asked for afresh failed, though the photo is still awaited', async () => {
    const { phase, retry } = watchImport([makeDrafted(fetching), new TypeError('Failed to fetch')])
    await vi.advanceTimersByTimeAsync(0)

    void retry()
    await vi.advanceTimersByTimeAsync(0)

    expect(phase.value).toBe('unreachable')
  })

  it('takes the wait for the photo up again after it was stopped, going on when the server cannot be reached', async () => {
    const { load, phase, detail: read, stop, resume } = watchImport([makeDrafted(fetching), new TypeError('Failed to fetch'), makeDrafted(kept)])
    await vi.advanceTimersByTimeAsync(0)
    stop()

    void resume()
    await vi.advanceTimersByTimeAsync(0)
    expect(load).toHaveBeenCalledTimes(2)
    expect(phase.value).toBe('drafted')

    await vi.advanceTimersByTimeAsync(1000)
    expect(read.value?.image?.state).toBe('Kept')
  })

  it('goes on waiting for the photo when the server answers that it is broken for a moment', async () => {
    const { phase, searching, detail } = watchImport([makeDrafted(fetching), new ApiProblem(502, undefined), makeDrafted(kept)])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(false)
    expect(detail.value!.image!.state).toBe('Kept')
  })

  it('reads nothing when the wait is taken up again and no photo is awaited', async () => {
    const { load, phase, resume } = watchImport([makeDrafted(kept), new TypeError('Failed to fetch')])
    await vi.advanceTimersByTimeAsync(0)

    void resume()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(load).toHaveBeenCalledTimes(1)
  })

  it('reads again after a poll that could not reach the server', async () => {
    const { phase, detail: read, searching } = watchImport([makeDrafted(fetching), new TypeError('Failed to fetch'), makeDrafted(kept)])

    await vi.advanceTimersByTimeAsync(1000)
    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(true)

    await vi.advanceTimersByTimeAsync(1000)
    expect(read.value?.image?.state).toBe('Kept')
  })

  it('gives the wait up at the limit while the server stays out of reach', async () => {
    const { load, phase, searching } = watchImport([makeDrafted(fetching), new TypeError('Failed to fetch')], { giveUpMs: 3000 })

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(false)
    expect(load.mock.calls.length).toBeLessThanOrEqual(5)
  })

  it('keeps the draft on screen and ends the wait when a poll is refused', async () => {
    const { load, phase, searching } = watchImport([makeDrafted(fetching), new ApiProblem(403, undefined)])

    await vi.advanceTimersByTimeAsync(10_000)

    expect(phase.value).toBe('drafted')
    expect(searching.value).toBe(false)
    expect(load).toHaveBeenCalledTimes(2)
  })

  it('reads nothing more once the page was left, however it is asked', async () => {
    const { load, retry, resume } = watchImport([makeDrafted(fetching)])
    await vi.advanceTimersByTimeAsync(0)
    scope?.stop()

    void resume()
    void retry()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(1)
  })

  it('stops reading when the page is left', async () => {
    const { load } = watchImport([makeDrafted(fetching)])
    await vi.advanceTimersByTimeAsync(0)
    scope?.stop()

    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(1)
  })
})
