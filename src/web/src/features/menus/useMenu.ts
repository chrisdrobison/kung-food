import { ref, shallowRef } from 'vue'
import type { Fraction, MenuDetail, NewMenu } from '@/api'
import * as source from './menuSource'

/** One menu as the page shows it. Every change answers with the whole menu, which replaces what is held. */
export function useMenu(menuId: string) {
  const menu = shallowRef<MenuDetail | null>(null)
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const problem = ref<string | null>(null)
  const missing = ref(false)
  const working = ref(false)

  async function load() {
    status.value = 'loading'
    problem.value = null
    try {
      menu.value = await source.loadMenu(menuId)
      status.value = 'ready'
    } catch (error) {
      const failure = source.failureOf(error)
      missing.value = failure.kind === 'notFound'
      problem.value = failure.message
      status.value = 'failed'
    }
  }

  // Whether the change was kept; a refusal or a lost connection is told in `problem` and the menu stays as it was.
  async function change(action: () => Promise<MenuDetail>) {
    if (working.value) return false
    working.value = true
    problem.value = null
    try {
      menu.value = await action()
      return true
    } catch (error) {
      problem.value = source.failureOf(error).message
      return false
    } finally {
      working.value = false
    }
  }

  async function remove() {
    if (working.value) return false
    working.value = true
    problem.value = null
    try {
      await source.deleteMenuOf(menuId)
      return true
    } catch (error) {
      problem.value = source.failureOf(error).message
      return false
    } finally {
      working.value = false
    }
  }

  void load()
  return {
    menu,
    status,
    problem,
    missing,
    working,
    load,
    edit: (changes: NewMenu) => change(() => source.changeMenuOf(menuId, changes)),
    remove,
    addDish: (recipeId: string, scale: Fraction) => change(() => source.addDish(menuId, recipeId, scale)),
    setScale: (dishId: string, scale: Fraction) => change(() => source.changeDishScale(menuId, dishId, scale)),
    removeDish: (dishId: string) => change(() => source.removeDish(menuId, dishId)),
  }
}
