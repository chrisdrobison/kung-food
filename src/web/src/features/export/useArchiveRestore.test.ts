import { effectScope, type EffectScope } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiProblem, type ArchiveRestoreDetail, type ArchiveRestoreState } from '@/api'
import { archiveMaxBytes, getArchiveRefusal } from './archiveRestore'
import { useArchiveRestore } from './useArchiveRestore'

const restore = (state: ArchiveRestoreState, id = 'restore-1'): ArchiveRestoreDetail => ({
  id,
  state,
  startedAt: '2026-12-10T10:00:00Z',
  recipesTotal: 2,
  recipesDone: state === 'Done' ? 2 : 1,
  fileName: 'kung-food.zip',
  summary:
    state === 'Done' ? { added: 2, alreadyHere: 0, photosAdded: 1, unreadable: [], cookbooksMade: [], cookbooksFilled: [] } : null,
})

const zip = (name = 'kung-food.zip', size = 10) => new File([new Uint8Array(size)], name)

let scope: EffectScope | undefined

function using(options: Parameters<typeof useArchiveRestore>[0]) {
  scope = effectScope()
  return scope.run(() => useArchiveRestore({ intervalMs: 1000, ...options }))!
}

beforeEach(() => vi.useFakeTimers())

afterEach(() => {
  scope?.stop()
  scope = undefined
  vi.useRealTimers()
})

describe('choosing an archive', () => {
  it.each([
    [null, 'Choose the zip'],
    [zip('recipes.pdf'), 'Choose the zip'],
    [zip('kung-food.zip', 0), 'empty'],
  ])('refuses %# before anything is uploaded', (file, phrase) => {
    expect(getArchiveRefusal(file)).toContain(phrase)
  })

  it('refuses a file over 100 MB and accepts one at the limit', () => {
    const big = { name: 'a.zip', size: archiveMaxBytes + 1 } as File
    const edge = { name: 'A.ZIP', size: archiveMaxBytes } as File

    expect(getArchiveRefusal(big)).toContain('100 MB')
    expect(getArchiveRefusal(edge)).toBeUndefined()
  })
})

describe('bringing an archive in', () => {
  it('finds the latest restore on return and reads it again while it runs, then stops when it is done', async () => {
    const load = vi.fn().mockResolvedValueOnce(restore('Running')).mockResolvedValue(restore('Done'))
    const { restore: seen, running } = using({ latest: async () => restore('Queued'), load })

    await vi.advanceTimersByTimeAsync(0)
    expect(seen.value?.state).toBe('Running')
    expect(running.value).toBe(true)

    await vi.advanceTimersByTimeAsync(1000)
    expect(seen.value?.state).toBe('Done')
    expect(running.value).toBe(false)

    await vi.advanceTimersByTimeAsync(10_000)
    expect(load).toHaveBeenCalledTimes(2)
  })

  it('shows the summary of a restore that ended while the member was away without reading it again', async () => {
    const load = vi.fn()
    const { restore: seen } = using({ latest: async () => restore('Done'), load })

    await vi.advanceTimersByTimeAsync(5000)

    expect(seen.value?.summary?.added).toBe(2)
    expect(load).not.toHaveBeenCalled()
  })

  it('has nothing to show when no restore was ever started or the list cannot be read', async () => {
    const none = using({ latest: async () => null })
    await vi.advanceTimersByTimeAsync(0)
    expect(none.restore.value).toBeNull()

    const down = using({
      latest: async () => {
        throw new TypeError('Failed to fetch')
      },
    })
    await vi.advanceTimersByTimeAsync(0)
    expect(down.restore.value).toBeNull()
    expect(down.failure.value).toBeNull()
  })

  it('uploads the chosen file, then reads the restore until it settles', async () => {
    const start = vi.fn().mockResolvedValue(restore('Queued'))
    const load = vi.fn().mockResolvedValue(restore('Done'))
    const chosen = zip()
    const { begin, restore: seen, starting } = using({ latest: async () => null, start, load })
    await vi.advanceTimersByTimeAsync(0)

    await begin(chosen)

    expect(start).toHaveBeenCalledWith(chosen)
    expect(starting.value).toBe(false)
    await vi.advanceTimersByTimeAsync(0)
    expect(seen.value?.state).toBe('Done')
  })

  it('does not upload a file the check refuses and says why', async () => {
    const start = vi.fn()
    const { begin, failure } = using({ latest: async () => null, start })
    await vi.advanceTimersByTimeAsync(0)

    await begin(zip('notes.txt'))

    expect(start).not.toHaveBeenCalled()
    expect(failure.value?.message).toContain('Choose the zip')
  })

  it('shows the answer of a refusal in the same words the server gave', async () => {
    const refused = new ApiProblem(400, {
      type: 'urn:kungfood:problem:archive-invalid',
      title: 'Archive',
      detail: 'That zip is not a Kung Food archive.',
    })
    const { begin, failure, restore: seen } = using({
      latest: async () => null,
      start: async () => {
        throw refused
      },
    })

    await begin(zip())

    expect(failure.value).toEqual({ kind: 'problem', message: 'That zip is not a Kung Food archive.' })
    expect(seen.value).toBeNull()
  })

  it('stops reading when the page is left', async () => {
    const load = vi.fn().mockResolvedValue(restore('Running'))
    using({ latest: async () => restore('Running'), load })
    await vi.advanceTimersByTimeAsync(0)

    scope?.stop()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(load).toHaveBeenCalledTimes(1)
  })
})
