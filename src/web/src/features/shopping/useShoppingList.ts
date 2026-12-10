import { ref } from 'vue'
import type { ShoppingListDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import * as source from './shoppingSource'

const list = ref<ShoppingListDetail | null>(null)
const status = ref<'idle' | 'loading' | 'ready' | 'failed'>('idle')
const problem = ref<string | null>(null)

// The highest version a notice has told of, how many changes of ours are in flight, and whether a read is running.
let heard = 0
let changing = 0
let reading = false
let readAgain = false

const versionOf = (detail: ShoppingListDetail) => Number(detail.version)
const behind = () => list.value !== null && heard > versionOf(list.value)

/** The household's shopping list, shared by the page and by the dialog on a recipe. Every change answers with the whole list. */
export function useShoppingList() {
  const live = useLiveStore()

  // A read that answers after a newer one must not put the older list back.
  function adopt(next: ShoppingListDetail, replace = false) {
    if (replace || !list.value || versionOf(next) >= versionOf(list.value)) list.value = next
    status.value = 'ready'
  }

  async function load() {
    status.value = 'loading'
    try {
      adopt(await source.loadShoppingList(), true)
    } catch (error) {
      problem.value = source.failureMessage(error)
      status.value = 'failed'
    }
    settle()
  }

  async function change(run: () => Promise<ShoppingListDetail>): Promise<boolean> {
    problem.value = null
    changing += 1
    try {
      adopt(await run())
      return true
    } catch (error) {
      problem.value = source.failureMessage(error)
      return false
    } finally {
      changing -= 1
      settle()
    }
  }

  // The tick shows at once; a refusal puts back what was held unless a newer list arrived meanwhile.
  async function setChecked(itemId: string, checked: boolean): Promise<boolean> {
    const before = list.value
    if (before) {
      list.value = {
        ...before,
        aisles: before.aisles.map((aisle) => ({ ...aisle, items: aisle.items.map((item) => (item.id === itemId ? { ...item, checked } : item)) })),
      }
    }
    const shown = list.value
    const kept = await change(() => source.setChecked(itemId, checked))
    if (!kept && list.value === shown) list.value = before
    return kept
  }

  /** Reads the list again, once, and again if a newer notice arrived meanwhile. Failing quietly leaves what is held. */
  async function refresh() {
    if (reading) {
      readAgain = true
      return
    }
    reading = true
    try {
      do {
        readAgain = false
        try {
          adopt(await source.loadShoppingList())
        } catch {
          return
        }
      } while (readAgain && behind())
    } finally {
      reading = false
    }
  }

  // A notice for a version we already hold, our own change's echo included, is not worth a read.
  function settle() {
    if (changing === 0 && !reading && behind()) void refresh()
  }

  /** Keeps the list in step with the household's other devices while the caller lives. Returns how to stop. */
  function follow() {
    heard = 0
    const stopNotices = live.onNotice('shopping-list', (version) => {
      heard = Math.max(heard, version)
      if (changing > 0) return
      if (reading) readAgain = true
      else settle()
    })
    const stopConnected = live.onConnected(() => {
      if (status.value === 'ready') void refresh()
    })
    return () => {
      stopNotices()
      stopConnected()
    }
  }

  return {
    list,
    status,
    problem,
    load,
    follow,
    refresh,
    putRecipe: (recipeId: string, scale: Parameters<typeof source.putRecipeOnList>[1], leftOut: string[]) =>
      change(() => source.putRecipeOnList(recipeId, scale, leftOut)),
    addByHand: (text: string) => change(() => source.addByHand(text)),
    setChecked,
    removeItem: (itemId: string) => change(() => source.removeItem(itemId)),
    removeRecipe: (recipeId: string) => change(() => source.takeRecipeOffList(recipeId)),
    clearChecked: () => change(() => source.clearChecked()),
  }
}
