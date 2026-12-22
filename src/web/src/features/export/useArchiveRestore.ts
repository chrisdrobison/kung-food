import { computed, onScopeDispose, ref, shallowRef } from 'vue'
import type { ArchiveRestoreDetail } from '@/api'
import { type Failure, toFailure } from '@/features/recipe/recipeSource'
import { getArchiveRefusal, loadArchiveRestore, loadLatestArchiveRestore, isSettled, startArchiveRestoreOf } from './archiveRestore'

export const archivePollIntervalMs = 1500

interface Options {
  start?: (file: File) => Promise<ArchiveRestoreDetail>
  load?: (restoreId: string) => Promise<ArchiveRestoreDetail>
  latest?: () => Promise<ArchiveRestoreDetail | null>
  intervalMs?: number
}

/** The household's latest archive restore: found again on return, started from a file, read again until it settles or the page is left. */
export function useArchiveRestore(options: Options = {}) {
  const {
    start = startArchiveRestoreOf,
    load = loadArchiveRestore,
    latest = loadLatestArchiveRestore,
    intervalMs = archivePollIntervalMs,
  } = options
  const restore = shallowRef<ArchiveRestoreDetail | null>(null)
  const failure = ref<Failure | null>(null)
  const starting = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined
  let run = 0

  function stop() {
    run++
    clearTimeout(timer)
  }

  async function poll(mine: number) {
    if (!restore.value || isSettled(restore.value)) return
    try {
      const read = await load(restore.value.id)
      if (mine !== run) return
      restore.value = read
      failure.value = null
    } catch (error) {
      if (mine !== run) return
      failure.value = toFailure(error)
    }
    if (mine === run && restore.value && !isSettled(restore.value)) timer = setTimeout(() => void poll(mine), intervalMs)
  }

  async function resume() {
    stop()
    const mine = run
    try {
      const found = await latest()
      if (mine !== run) return
      restore.value = found
      failure.value = null
    } catch {
      return
    }
    void poll(mine)
  }

  async function begin(file: File) {
    const refusal = getArchiveRefusal(file)
    if (refusal) {
      failure.value = { kind: 'problem', message: refusal }
      return
    }
    stop()
    const mine = run
    starting.value = true
    failure.value = null
    try {
      const started = await start(file)
      if (mine !== run) return
      restore.value = started
    } catch (error) {
      if (mine !== run) return
      failure.value = toFailure(error)
      return
    } finally {
      if (mine === run) starting.value = false
    }
    void poll(mine)
  }

  const running = computed(() => !!restore.value && !isSettled(restore.value))

  onScopeDispose(stop)
  void resume()
  return { restore, failure, starting, running, begin }
}
