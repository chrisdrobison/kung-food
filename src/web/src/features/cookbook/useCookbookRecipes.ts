import { computed, nextTick, ref } from 'vue'
import { ApiProblem, type RecipeListItem } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import { type Delta, moveTo, stepBy } from './cookbookOrder'
import { addRecipeTo, failureMessage, loadCookbook, removeRecipeFrom, saveOrder } from './cookbookSource'

const sentence = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

export interface CookbookRecipeOperations {
  reload: () => Promise<RecipeListItem[]>
  saveOrder: (recipeIds: string[]) => Promise<void>
  remove: (recipeId: string) => Promise<void>
  add: (recipeId: string) => Promise<void>
}

/** The household's own cookbook: the calls the cookbook page makes. */
export const ownCookbookOperations = (cookbookId: string): CookbookRecipeOperations => ({
  reload: async () => (await loadCookbook(cookbookId)).recipes,
  saveOrder: (recipeIds) => saveOrder(cookbookId, recipeIds),
  remove: (recipeId) => removeRecipeFrom(cookbookId, recipeId),
  add: (recipeId) => addRecipeTo(cookbookId, recipeId),
})

/**
 * The recipes of one cookbook in its order. A change shows at once and is sent in turn; a refused one puts the recipes back
 * as the server last had them and says so.
 */
export function useCookbookRecipes(
  cookbookId: string,
  name: () => string,
  first: RecipeListItem[],
  operations: CookbookRecipeOperations = ownCookbookOperations(cookbookId),
) {
  const recipes = ref<RecipeListItem[]>([...first])
  const saveState = ref<'idle' | 'saving' | 'saved'>('idle')
  const problem = ref<string | null>(null)
  const announcement = ref('')

  let confirmed = [...first]
  let chain: Promise<unknown> = Promise.resolve()
  let epoch = 0
  let waiting = 0

  const ids = computed(() => new Set(recipes.value.map((recipe) => recipe.id)))

  async function announce(text: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = text
  }

  // Each change waits for the ones before it. After a refusal the ones queued behind it are dropped.
  function enqueue(task: () => Promise<void>): Promise<boolean> {
    const mine = epoch
    waiting += 1
    saveState.value = 'saving'
    const run = chain.then(async () => {
      if (mine !== epoch) return false
      try {
        await task()
        return true
      } catch (error) {
        epoch += 1
        await putBack(error)
        return false
      }
    })
    chain = run.finally(() => {
      waiting -= 1
      if (waiting === 0 && saveState.value === 'saving') saveState.value = 'saved'
    })
    return run
  }

  async function putBack(error: unknown) {
    const mismatch = error instanceof ApiProblem && error.type?.endsWith('cookbook-order-mismatch')
    if (mismatch) {
      try {
        confirmed = await operations.reload()
        recipes.value = [...confirmed]
        problem.value = 'Someone else changed this cookbook, so it was loaded again. Your change was not saved.'
        announce(problem.value)
        saveState.value = 'idle'
        return
      } catch {
        // Fall through to the plain message.
      }
    }
    recipes.value = [...confirmed]
    problem.value = `The change could not be saved, so the cookbook was put back as it was. ${failureMessage(failureOf(error))}`
    announce('The change was not saved. The cookbook was put back as it was.')
    saveState.value = 'idle'
  }

  function reorder(next: RecipeListItem[], message: string) {
    problem.value = null
    recipes.value = next
    announce(message)
    const order = next.map((recipe) => recipe.id)
    void enqueue(async () => {
      await operations.saveOrder(order)
      confirmed = next
    })
  }

  const placed = (recipe: RecipeListItem, index: number, count: number) =>
    `${sentence(recipe.title)} moved to position ${index + 1} of ${count}.`

  /** A recipe dropped at an index by mouse or touch. */
  function drop(id: string, index: number) {
    const recipe = recipes.value.find((r) => r.id === id)
    const moved = recipe && moveTo(recipes.value, id, index)
    if (recipe && moved) reorder(moved.items, placed(recipe, moved.index, moved.items.length))
  }

  /** A recipe moved one place by keyboard. False at the edge, which is announced. */
  function step(id: string, delta: Delta) {
    const recipe = recipes.value.find((r) => r.id === id)
    if (!recipe) return false
    const moved = stepBy(recipes.value, id, delta)
    if (!moved) {
      announce(`${sentence(recipe.title)} is already ${delta < 0 ? 'first' : 'last'}.`)
      return false
    }
    reorder(moved.items, placed(recipe, moved.index, moved.items.length))
    return true
  }

  /** True once the server has taken the recipe out of the cookbook. */
  function remove(id: string) {
    const recipe = recipes.value.find((r) => r.id === id)
    if (!recipe) return Promise.resolve(false)
    problem.value = null
    return enqueue(async () => {
      await operations.remove(id)
      recipes.value = recipes.value.filter((r) => r.id !== id)
      confirmed = confirmed.filter((r) => r.id !== id)
      announce(`${sentence(recipe.title)} removed from ${name()}.`)
    })
  }

  /** True once the server has put the recipe at the end of the cookbook. A recipe already there is left alone. */
  function add(recipe: RecipeListItem) {
    if (ids.value.has(recipe.id)) return Promise.resolve(true)
    problem.value = null
    return enqueue(async () => {
      await operations.add(recipe.id)
      recipes.value = [...recipes.value, recipe]
      confirmed = [...confirmed, recipe]
      announce(`${sentence(recipe.title)} added to ${name()}.`)
    })
  }

  return { recipes, ids, saveState, problem, announcement, drop, step, remove, add, announce }
}
