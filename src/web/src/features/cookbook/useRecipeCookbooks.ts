import { computed, reactive, ref, watch } from 'vue'
import { ApiProblem } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { useErrorToast } from '@/ui/useErrorToast'
import {
  type CookbookSummary,
  type RecipeCookbook,
  NAME_MAX_LENGTH,
  addRecipeTo,
  createNamedCookbook,
  getFailureMessage,
  loadCookbooks,
  loadCookbooksOfRecipe,
  removeRecipeFrom,
} from './cookbookSource'

export type RecipeCookbooksState = ReturnType<typeof useRecipeCookbooks>

/** The cookbooks that hold a recipe and all the household has, and putting the recipe in and out of them. Read unless `offline`. */
export function useRecipeCookbooks(recipeId: string, title: string, offline: boolean) {
  const holding = ref<RecipeCookbook[]>([])
  const all = ref<CookbookSummary[]>([])
  const loaded = ref(false)
  const open = ref(false)
  const status = ref('')
  const problem = ref<string | null>(null)
  useErrorToast(problem)
  const busy = ref<string | null>(null)
  const newName = ref('')
  const nameError = ref<string | undefined>()

  const held = computed(() => new Set(holding.value.map((cookbook) => cookbook.id)))
  const compareByName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name)

  async function load() {
    if (offline) return
    try {
      const [of, every] = await Promise.all([loadCookbooksOfRecipe(recipeId), loadCookbooks()])
      holding.value = of
      all.value = every
      loaded.value = true
    } catch {
      // The control stays hidden when the cookbooks cannot be read.
    }
  }
  void load()

  watch(open, (now) => {
    if (!now) return
    problem.value = null
    status.value = ''
    nameError.value = undefined
  })

  async function toggle(cookbook: { id: string; name: string }, on: boolean) {
    if (busy.value) return
    busy.value = cookbook.id
    problem.value = null
    try {
      if (on) {
        await addRecipeTo(cookbook.id, recipeId)
        holding.value = [...holding.value, { id: cookbook.id, name: cookbook.name }].sort(compareByName)
        status.value = `${title} added to ${cookbook.name}.`
      } else {
        await removeRecipeFrom(cookbook.id, recipeId)
        holding.value = holding.value.filter((c) => c.id !== cookbook.id)
        status.value = `${title} removed from ${cookbook.name}.`
      }
    } catch (error) {
      problem.value = `Could not change ${cookbook.name}. ${getFailureMessage(toFailure(error))}`
      status.value = ''
    } finally {
      busy.value = null
    }
  }

  async function create() {
    if (busy.value) return
    nameError.value = undefined
    problem.value = null
    const name = newName.value.trim().replace(/\s+/g, ' ')
    if (!name) {
      nameError.value = 'Give the cookbook a name.'
      return
    }
    if (name.length > NAME_MAX_LENGTH) {
      nameError.value = `A cookbook's name is at most ${NAME_MAX_LENGTH} characters.`
      return
    }
    busy.value = 'new'
    try {
      const made = await createNamedCookbook(name, '')
      all.value = [...all.value, made].sort(compareByName)
      newName.value = ''
      busy.value = null
      await toggle(made, true)
    } catch (error) {
      const type = error instanceof ApiProblem ? (error.type?.split(':').pop() ?? '') : ''
      const message = getFailureMessage(toFailure(error))
      if (type === 'cookbook-name-invalid' || type === 'cookbook-name-taken') nameError.value = message
      else problem.value = message
    } finally {
      if (busy.value === 'new') busy.value = null
    }
  }

  return reactive({ holding, all, loaded, open, status, busy, newName, nameError, held, toggle, create })
}
