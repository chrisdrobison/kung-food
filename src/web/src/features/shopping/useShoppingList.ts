import { ref } from 'vue'
import type { ShoppingListDetail } from '@/api'
import * as source from './shoppingSource'

const list = ref<ShoppingListDetail | null>(null)
const status = ref<'idle' | 'loading' | 'ready' | 'failed'>('idle')
const problem = ref<string | null>(null)

/** The household's shopping list, shared by the page and by the dialog on a recipe. Every change answers with the whole list. */
export function useShoppingList() {
  async function load() {
    status.value = 'loading'
    try {
      list.value = await source.loadShoppingList()
      status.value = 'ready'
    } catch (error) {
      problem.value = source.failureMessage(error)
      status.value = 'failed'
    }
  }

  async function change(run: () => Promise<ShoppingListDetail>): Promise<boolean> {
    problem.value = null
    try {
      list.value = await run()
      status.value = 'ready'
      return true
    } catch (error) {
      problem.value = source.failureMessage(error)
      return false
    }
  }

  return {
    list,
    status,
    problem,
    load,
    putRecipe: (recipeId: string, scale: Parameters<typeof source.putRecipeOnList>[1], leftOut: string[]) =>
      change(() => source.putRecipeOnList(recipeId, scale, leftOut)),
    addByHand: (text: string) => change(() => source.addByHand(text)),
    setChecked: (itemId: string, checked: boolean) => change(() => source.setChecked(itemId, checked)),
    removeItem: (itemId: string) => change(() => source.removeItem(itemId)),
    removeRecipe: (recipeId: string) => change(() => source.takeRecipeOffList(recipeId)),
    clearChecked: () => change(() => source.clearChecked()),
  }
}
