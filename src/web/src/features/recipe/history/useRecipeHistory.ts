import { reactive, ref } from 'vue'
import { ApiProblem } from '@/api'
import { useAppToast } from '@/ui/useAppToast'
import { type Failure, toFailure, loadRecipe, loadVersionChanges, loadVersions, restoreVersion } from '../recipeSource'
import { useRecipeViewSettings } from '../useRecipeViewSettings'
import { describeChanges } from './changeSentences'

export interface HistoryEntry {
  version: number
  savedBy: string
  savedAt: string
  current: boolean
  /** Null for the oldest saved version, which has nothing before it to compare with. */
  changes: { status: 'loading' | 'ready' | 'failed'; sentences: string[] } | null
}

const FORMER_MEMBER = 'a former member'

/** The saves of one recipe, newest first, each with what it changed, and the restore of an earlier one. */
export function useRecipeHistory(recipeId: string) {
  const { units } = useRecipeViewSettings(recipeId)
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const failure = ref<Failure | null>(null)
  const title = ref('')
  const entries = ref<HistoryEntry[]>([])
  const problem = ref<string | null>(null)
  const toast = useAppToast()
  const confirming = ref<number | null>(null)
  const working = ref(false)

  async function load() {
    try {
      const [recipe, versions] = await Promise.all([loadRecipe(recipeId), loadVersions(recipeId)])
      title.value = recipe.data.title
      const saved = [...versions].map((v) => ({ ...v, version: Number(v.version) })).sort((a, b) => b.version - a.version)
      entries.value = saved.map((v, index) =>
        reactive<HistoryEntry>({
          version: v.version,
          savedBy: v.savedByName ?? FORMER_MEMBER,
          savedAt: v.savedAt,
          current: index === 0,
          changes: index === saved.length - 1 ? null : { status: 'loading', sentences: [] },
        }),
      )
      status.value = 'ready'
      saved.forEach((_, index) => {
        const older = saved[index + 1]
        if (older) void loadChanges(entries.value[index]!, older.version)
      })
    } catch (error) {
      failure.value = toFailure(error)
      status.value = 'failed'
    }
  }

  async function loadChanges(entry: HistoryEntry, since: number) {
    try {
      const changes = await loadVersionChanges(recipeId, entry.version, since)
      entry.changes = { status: 'ready', sentences: describeChanges(changes, units.value === 'weight' ? 'metric' : units.value) }
    } catch {
      entry.changes = { status: 'failed', sentences: [] }
    }
  }

  async function restore() {
    const version = confirming.value
    const current = entries.value[0]
    if (version === null || !current) return
    working.value = true
    problem.value = null
    try {
      const restored = await restoreVersion(recipeId, version, current.version)
      confirming.value = null
      await load()
      toast.say(`Version ${version} is restored. It is saved as version ${restored.version}.`)
    } catch (error) {
      confirming.value = null
      if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:recipe-changed') {
        await load()
        problem.value = 'Someone saved this recipe since you opened its versions, so nothing was restored. Choose again.'
      } else {
        problem.value = toFailure(error).message
      }
    } finally {
      working.value = false
    }
  }

  const ask = (version: number) => {
    problem.value = null
    confirming.value = version
  }
  const cancel = () => {
    confirming.value = null
  }

  function retry() {
    status.value = 'loading'
    return load()
  }

  void load()
  return { status, failure, title, entries, problem, confirming, working, ask, cancel, restore, retry }
}
