import { computed, onScopeDispose, ref, shallowRef } from 'vue'
import { ApiProblem, type ImportDetail } from '@/api'
import { type Failure, toFailure } from '@/features/recipe/recipeSource'
import { loadImport } from './importSource'

export const pollIntervalMs = 1500
export const giveUpAfterMs = 60_000

export type ImportPhase =
  | 'loading'
  | 'progress'
  | 'timedOut'
  | 'choose'
  | 'drafted'
  | 'failed'
  | 'saved'
  | 'recipeDeleted'
  | 'discarded'
  | 'notFound'
  | 'unreachable'
  | 'error'

interface Options {
  load?: (importId: string) => Promise<ImportDetail>
  intervalMs?: number
  giveUpMs?: number
}

const isBeingRead = (state: string) => state === 'Queued' || state === 'Fetched'

/** Whether the import, or any recipe chosen from it, is still being read. */
const isStillRunning = (detail: ImportDetail) =>
  isBeingRead(detail.state) || (detail.state === 'NeedsChoice' && (detail.children ?? []).some((child) => isBeingRead(child.state)))

const isFetchingPhoto = (detail: ImportDetail) => detail.state === 'Drafted' && detail.image?.state === 'Fetching'

/** One import, read again while it is queued or fetched (or, waiting for a choice, while a chosen recipe is, or, drafted, while its page photo is being copied), until it settles, the page is left or the wait is too long. */
export function useImport(importId: string, options: Options = {}) {
  const { load = loadImport, intervalMs = pollIntervalMs, giveUpMs = giveUpAfterMs } = options
  const detail = shallowRef<ImportDetail | null>(null)
  const failure = ref<Failure | null>(null)
  const gaveUp = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined
  let startedAt = 0
  let run = 0
  let left = false

  function stop() {
    run++
    clearTimeout(timer)
  }

  function scheduleRead(mine: number) {
    if (Date.now() - startedAt >= giveUpMs) gaveUp.value = true
    else timer = setTimeout(() => void read(mine, true), intervalMs)
  }

  async function read(mine: number, timed = false) {
    try {
      const latest = await load(importId)
      if (mine !== run) return
      detail.value = latest
      failure.value = null
      if (isStillRunning(latest) || isFetchingPhoto(latest)) scheduleRead(mine)
    } catch (error) {
      if (mine !== run) return
      // A poll that only awaited the photo leaves the draft in the editor.
      if (!timed || !detail.value || !isFetchingPhoto(detail.value)) failure.value = toFailure(error)
      else if (error instanceof ApiProblem && error.status < 500) gaveUp.value = true
      else scheduleRead(mine)
    }
  }

  function start(timed = false) {
    if (left) return Promise.resolve()
    stop()
    gaveUp.value = false
    failure.value = null
    startedAt = Date.now()
    return read(run, timed)
  }

  /** Takes up the wait for a photo again after `stop`; a failed read leaves the draft as it is. */
  function resume() {
    if (detail.value && isFetchingPhoto(detail.value)) return start(true)
  }

  const phase = computed<ImportPhase>(() => {
    if (failure.value) return failure.value.kind === 'problem' ? 'error' : failure.value.kind
    const current = detail.value
    if (!current) return 'loading'
    if (current.state === 'NeedsChoice') return 'choose'
    if (isStillRunning(current)) return gaveUp.value ? 'timedOut' : 'progress'
    if (current.state === 'RecipeDeleted') return 'recipeDeleted'
    return current.state.toLowerCase() as 'drafted' | 'failed' | 'saved' | 'discarded'
  })

  const searching = computed(() => !gaveUp.value && detail.value !== null && isFetchingPhoto(detail.value))

  onScopeDispose(() => {
    left = true
    stop()
  })
  void start()
  return { detail, failure, phase, searching, retry: () => start(), resume, stop }
}
