import { computed, onScopeDispose, ref, shallowRef } from 'vue'
import type { ImportListItem } from '@/api'
import { type Failure, toFailure } from '@/features/recipe/recipeSource'
import { loadImportQueue } from './importSource'
import { pollIntervalMs } from './useImport'

interface Options {
  load?: () => Promise<ImportListItem[]>
  intervalMs?: number
  hidden?: () => boolean
}

export interface QueueEntry {
  item: ImportListItem
  children: ImportListItem[]
}

export const isBeingRead = (item: ImportListItem) => item.state === 'Queued' || item.state === 'Fetched'

/** What each state is called to a member. */
export const getStateLabel = (state: ImportListItem['state']) =>
  state === 'Queued' || state === 'Fetched'
    ? 'Being read'
    : state === 'NeedsChoice'
      ? 'Waiting for you to choose recipes'
      : state === 'Drafted'
        ? 'Ready to review'
        : state === 'Failed'
          ? 'Did not work'
          : state

/** Chosen recipes sit under the import of their document, newest first; one whose document is not listed stands alone. */
export function groupQueue(items: ImportListItem[]): QueueEntry[] {
  const ids = new Set(items.map((item) => item.id))
  return items
    .filter((item) => !item.parentId || !ids.has(item.parentId))
    .map((item) => ({
      item,
      children: items
        .filter((child) => child.parentId === item.id)
        .sort((a, b) => Number(a.partIndex ?? 0) - Number(b.partIndex ?? 0)),
    }))
}

/** The household's unfinished imports, read again while any is being read, and not while the page is hidden. */
export function useImportQueue(options: Options = {}) {
  const { load = loadImportQueue, intervalMs = pollIntervalMs, hidden = () => document.hidden } = options
  const items = shallowRef<ImportListItem[] | null>(null)
  const failure = ref<Failure | null>(null)
  let timer: ReturnType<typeof setTimeout> | undefined
  let run = 0

  const entries = computed(() => groupQueue(items.value ?? []))

  function schedule(mine: number) {
    clearTimeout(timer)
    if (mine !== run || !items.value?.some(isBeingRead) || hidden()) return
    timer = setTimeout(() => {
      if (!hidden()) void read(mine)
    }, intervalMs)
  }

  async function read(mine: number) {
    try {
      const latest = await load()
      if (mine !== run) return
      items.value = latest
      failure.value = null
    } catch (error) {
      if (mine !== run) return
      failure.value = toFailure(error)
      return
    }
    schedule(mine)
  }

  function refresh() {
    run++
    clearTimeout(timer)
    return read(run)
  }

  function resume() {
    if (!hidden()) void refresh()
  }

  document.addEventListener('visibilitychange', resume)
  onScopeDispose(() => {
    run++
    clearTimeout(timer)
    document.removeEventListener('visibilitychange', resume)
  })
  void refresh()
  return { items, entries, failure, refresh }
}
