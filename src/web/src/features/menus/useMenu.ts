import { onBeforeUnmount, ref, shallowRef } from 'vue'
import type { Fraction, MenuDetail, MenuDishDetail, NewMenu } from '@/api'
import { createKeyedQueue } from '@/features/household/createKeyedQueue'
import { useAppToast } from '@/ui/useAppToast'
import * as source from './menuSource'

/**
 * One menu as the page shows it. Changes go one after another, and each answers with the whole menu, which replaces what is held, so an
 * older answer never lands on a newer one.
 */
export function useMenu(menuId: string) {
  const menu = shallowRef<MenuDetail | null>(null)
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const problem = ref<string | null>(null)
  const missing = ref(false)
  const deleting = ref(false)
  const queue = createKeyedQueue()
  const toast = useAppToast()
  let left = false
  onBeforeUnmount(() => (left = true))

  async function load() {
    status.value = 'loading'
    problem.value = null
    try {
      menu.value = await source.loadMenu(menuId)
      status.value = 'ready'
    } catch (error) {
      const failure = source.toFailure(error)
      missing.value = failure.kind === 'notFound'
      problem.value = failure.message
      status.value = 'failed'
    }
  }

  /** Applies a change in its turn; answers with why it failed, or null. */
  const apply = (action: () => Promise<MenuDetail>) =>
    queue(menuId, async () => {
      try {
        menu.value = await action()
        return null
      } catch (error) {
        return source.toFailure(error).message
      }
    })

  /** Applies a change and says whether it was kept; a failure is set in `problem`, or told at once when the page has been left. */
  async function change(action: () => Promise<MenuDetail>) {
    problem.value = null
    const failure = await apply(action)
    if (failure !== null) problem.value = failure
    if (failure !== null && left) toast.fail(failure)
    return failure === null
  }

  /** Takes a dish off and offers to put it back where it was at its scale; a dish whose recipe is gone cannot be put back. */
  async function takeOff(dish: MenuDishDetail) {
    let position = 0
    const taken = await change(() => {
      position = menu.value!.dishes.findIndex((each) => each.id === dish.id)
      return source.removeDish(menuId, dish.id)
    })
    if (taken && !dish.recipeGone) toast.offerUndo(`Took ${dish.title} off.`, () => apply(() => source.addDish(menuId, dish.recipeId, dish.scale, position)))
    return taken
  }

  async function remove() {
    if (deleting.value) return false
    deleting.value = true
    problem.value = null
    try {
      await source.deleteMenuOf(menuId)
      return true
    } catch (error) {
      problem.value = source.toFailure(error).message
      return false
    } finally {
      deleting.value = false
    }
  }

  /** Keeps a dish's scale; answers with the dish as kept, or null. */
  async function setScale(dishId: string, scale: Fraction) {
    const kept = await change(() => source.changeDishScale(menuId, dishId, scale))
    return kept ? (menu.value?.dishes.find((dish) => dish.id === dishId) ?? null) : null
  }

  void load()
  return {
    menu,
    status,
    problem,
    missing,
    deleting,
    load,
    edit: (changes: NewMenu) => change(() => source.changeMenuOf(menuId, changes)),
    remove,
    addDish: (recipeId: string) => change(() => source.addDish(menuId, recipeId)),
    setScale,
    takeOff,
  }
}
