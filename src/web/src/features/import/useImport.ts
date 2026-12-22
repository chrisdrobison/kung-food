import { computed, onScopeDispose, ref, shallowRef } from 'vue'
import type { ImportDetail } from '@/api'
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

  function stop() {
    run++
    clearTimeout(timer)
  }

  async function read(mine: number) {
    try {
      const latest = await load(importId)
      if (mine !== run) return
      detail.value = latest
      failure.value = null
      if (!isStillRunning(latest) && !isFetchingPhoto(latest)) return
      if (Date.now() - startedAt >= giveUpMs) {
        gaveUp.value = true
        return
      }
      timer = setTimeout(() => void read(mine), intervalMs)
    } catch (error) {
      if (mine !== run) return
      failure.value = toFailure(error)
    }
  }

  function start() {
    stop()
    gaveUp.value = false
    failure.value = null
    startedAt = Date.now()
    return read(run)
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

  onScopeDispose(stop)
  void start()
  return { detail, failure, phase, searching, retry: start, stop }
}
