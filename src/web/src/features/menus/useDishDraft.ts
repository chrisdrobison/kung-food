import { onBeforeUnmount, shallowRef, watch } from 'vue'
import type { Fraction, MenuDishDetail } from '@/api'

interface Draft {
  dishId: string
  scale: Fraction
  dirty: boolean
  saving: number
  timer?: ReturnType<typeof setTimeout>
}

const wait = 500

/**
 * The scale of the dish shown, saved half a second after the last change. `save` answers with the dish as kept, or null when the change
 * failed, and then the scale goes back.
 */
export function useDishDraft(readDish: () => MenuDishDetail | null, save: (dishId: string, scale: Fraction) => Promise<MenuDishDetail | null>) {
  const scale = shallowRef<Fraction | null>(null)
  let draft: Draft | null = null
  /** Every dish shown so far, so one opened again while it is saved goes on from what is being saved. */
  const drafts = new Map<string, Draft>()

  function show(mine: Draft, next: Fraction) {
    mine.scale = next
    if (mine === draft) scale.value = { ...next }
  }

  async function send(mine: Draft) {
    clearTimeout(mine.timer)
    if (!mine.dirty) return
    mine.dirty = false
    mine.saving += 1
    const kept = await save(mine.dishId, mine.scale)
    mine.saving -= 1
    if (mine.dirty || mine.saving > 0) return
    const server = kept ?? readDish()
    if (server?.id === mine.dishId) show(mine, server.scale)
  }

  /** Saves at once what is waiting. */
  const flush = () => (draft ? send(draft) : Promise.resolve())

  /** Drops what is waiting and goes back to the scale as kept. */
  function discard() {
    if (!draft) return
    clearTimeout(draft.timer)
    draft.dirty = false
    const kept = readDish()
    if (draft.saving === 0 && kept) show(draft, kept.scale)
  }

  function change(next: Fraction) {
    const mine = draft
    if (!mine || (next.numerator === mine.scale.numerator && next.denominator === mine.scale.denominator)) return
    show(mine, next)
    mine.dirty = true
    clearTimeout(mine.timer)
    mine.timer = setTimeout(() => void send(mine), wait)
  }

  watch(
    readDish,
    (dish) => {
      if (dish && draft?.dishId === dish.id) {
        if (!draft.dirty && draft.saving === 0) show(draft, dish.scale)
        return
      }
      void flush()
      draft = null
      if (!dish) return
      draft = drafts.get(dish.id) ?? { dishId: dish.id, scale: dish.scale, dirty: false, saving: 0 }
      drafts.set(dish.id, draft)
      show(draft, draft.saving > 0 ? draft.scale : dish.scale)
    },
    { immediate: true },
  )
  onBeforeUnmount(() => void flush())

  return { scale, change, flush, discard }
}
