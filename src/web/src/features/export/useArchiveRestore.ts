import { computed, onScopeDispose, ref, shallowReactive, shallowRef, type UnwrapNestedRefs } from 'vue'
import type { ArchiveRestoreDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { type Failure, toFailure } from '@/features/recipe/recipeSource'
import { useAppToast } from '@/ui/useAppToast'
import { getArchiveRefusal, loadArchiveRestore, loadLatestArchiveRestore, isSettled, startArchiveRestoreOf } from './archiveRestore'

export const archivePollIntervalMs = 1500

interface Options {
  start?: (file: File) => Promise<ArchiveRestoreDetail>
  load?: (restoreId: string) => Promise<ArchiveRestoreDetail>
  latest?: () => Promise<ArchiveRestoreDetail | null>
  intervalMs?: number
  openHousehold?: () => string
  /** Tells of an upload that failed after another household was opened. */
  report?: (fileName: string, words: string) => void
}

function makeUploadReport() {
  const toast = useAppToast()
  return (fileName: string, words: string) => toast.fail(words, `${fileName} was not brought in`)
}

/** The household's latest archive restore: found again on return, started from a file, read again until it settles or the page is left. */
export function useArchiveRestore(options: Options = {}) {
  const {
    start = startArchiveRestoreOf,
    load = loadArchiveRestore,
    latest = loadLatestArchiveRestore,
    intervalMs = archivePollIntervalMs,
    openHousehold = () => useHouseholdStore().householdId ?? '',
    report = makeUploadReport(),
  } = options
  const restore = shallowRef<ArchiveRestoreDetail | null>(null)
  const failure = ref<Failure | null>(null)
  const uploads = shallowReactive(new Map<string, string>())
  /** The name of the file being sent for the household open now. */
  const sending = computed(() => uploads.get(openHousehold()) ?? null)
  const starting = computed(() => sending.value !== null)
  let left = false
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
    if (starting.value) return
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
    const householdId = openHousehold()
    if (uploads.has(householdId)) return
    failure.value = null
    const refusal = getArchiveRefusal(file)
    if (refusal) {
      failure.value = { kind: 'problem', message: refusal }
      return
    }
    stop()
    uploads.set(householdId, file.name)
    let started: ArchiveRestoreDetail
    try {
      started = await start(file)
    } catch (error) {
      uploads.delete(householdId)
      if (left) return
      if (openHousehold() === householdId) failure.value = toFailure(error)
      else report(file.name, toFailure(error).message)
      return
    }
    uploads.delete(householdId)
    if (left || openHousehold() !== householdId) return
    stop()
    restore.value = started
    void poll(run)
  }

  const running = computed(() => !!restore.value && !isSettled(restore.value))

  /** Forgets one household's restore and upload, then finds the latest of the household now open. */
  function reset() {
    stop()
    restore.value = null
    failure.value = null
    void resume()
  }

  onScopeDispose(() => {
    left = true
    stop()
  })
  void resume()
  return { restore, failure, sending, starting, running, begin, resume, reset }
}

export type ArchiveRestore = UnwrapNestedRefs<ReturnType<typeof useArchiveRestore>>
