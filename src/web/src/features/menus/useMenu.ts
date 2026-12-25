import { onBeforeUnmount, ref, shallowRef } from 'vue'
import type { Fraction, MenuDetail, MenuDishDetail, NewMenu } from '@/api'
import { createKeyedQueue } from '@/features/household/createKeyedQueue'
import { useAppToast } from '@/ui/useAppToast'
import * as source from './menuSource'
import { refreshMenuList } from './useMenus'

/** One for the whole app, so a page opened again saves after what the page before it was still saving. */
const queue = createKeyedQueue()
/** Shows a menu's newest answer on the page that has it on screen now. */
const onScreen = new Map<string, (next: MenuDetail) => void>()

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
  const toast = useAppToast()

  /** How many answers this page has shown. */
  let shown = 0
  function show(next: MenuDetail) {
    shown += 1
    menu.value = next
  }
  onScreen.set(menuId, show)
  onBeforeUnmount(() => {
    if (onScreen.get(menuId) === show) onScreen.delete(menuId)
  })

  function accept(next: MenuDetail) {
    const showOnPage = onScreen.get(menuId)
    if (showOnPage !== show) show(next)
    if (showOnPage) showOnPage(next)
    else void refreshMenuList()
  }

  async function load() {
    status.value = 'loading'
    problem.value = null
    try {
      const before = shown
      const read = await source.loadMenu(menuId)
      // A change saved while it was read is newer than it.
      if (shown === before) show(read)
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
        accept(await action())
        return null
      } catch (error) {
        const failure = source.toFailure(error)
        // With no answer the change may have been kept, and a dish not found is gone: only reading the menu again tells.
        if (failure.kind !== 'problem') await source.loadMenu(menuId).then(accept, () => undefined)
        return failure.message
      }
    })

  /** Applies a change and says whether it was kept; a failure is told in a toast. */
  async function change(action: () => Promise<MenuDetail>) {
    const failure = await apply(action)
    if (failure !== null) toast.fail(failure)
    return failure === null
  }

  /** Takes a dish off and offers to put it back where it was at its scale; a dish whose recipe is gone cannot be put back. */
  async function takeOff(dishId: string) {
    let position = -1
    let dish: MenuDishDetail | undefined
    const taken = await change(async () => {
      position = menu.value!.dishes.findIndex((each) => each.id === dishId)
      dish = menu.value!.dishes[position]
      return dish ? source.removeDish(menuId, dishId) : menu.value!
    })
    if (!taken || !dish) return taken
    const { title, recipeId, recipeGone, scale } = dish
    if (!recipeGone) toast.offerUndo(`Took ${title} off.`, () => apply(() => source.addDish(menuId, recipeId, scale, position)))
    return true
  }

  async function remove() {
    if (deleting.value) return false
    deleting.value = true
    try {
      await source.deleteMenuOf(menuId)
      return true
    } catch (error) {
      toast.fail(source.toFailure(error).message)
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
