import { onBeforeUnmount, shallowRef, watch } from 'vue'
import type { Fraction, MenuDishDetail } from '@/api'

interface Draft {
  dishId: string
  scale: Fraction
  /** The scale last sent, or the kept one when nothing is on its way. */
  sent: Fraction
  /** Whether `scale` waits to be sent. */
  dirty: boolean
  /** Whether the member is in the middle of typing something that is no scale yet. */
  held: boolean
  saving: number
  timer?: ReturnType<typeof setTimeout>
}

const wait = 500

const isSameScale = (a: Fraction, b: Fraction) => a.numerator === b.numerator && a.denominator === b.denominator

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

  /** Takes the scale the server holds, and shows it unless the member is changing it. */
  function settle(mine: Draft, kept: Fraction) {
    mine.sent = kept
    if (!mine.dirty && !mine.held) show(mine, kept)
  }

  async function send(mine: Draft) {
    clearTimeout(mine.timer)
    if (!mine.dirty) return
    mine.dirty = false
    mine.sent = mine.scale
    mine.saving += 1
    const kept = await save(mine.dishId, mine.scale)
    mine.saving -= 1
    if (mine.saving > 0) return
    const server = kept ?? readDish()
    if (server?.id === mine.dishId) settle(mine, server.scale)
  }

  function change(next: Fraction) {
    const mine = draft
    if (!mine) return
    clearTimeout(mine.timer)
    mine.held = false
    mine.dirty = !isSameScale(next, mine.sent)
    show(mine, next)
    if (mine.dirty) mine.timer = setTimeout(() => void send(mine), wait)
  }

  /** Drops what waits to be sent while the member types on, and changes nothing they see. */
  function hold() {
    if (!draft) return
    clearTimeout(draft.timer)
    draft.dirty = false
    draft.held = true
  }

  /** Ends the typing: goes back to the scale last sent when it came to nothing. */
  function release(mine: Draft) {
    if (!mine.held) return
    mine.held = false
    show(mine, mine.sent)
  }

  /** Saves at once what is waiting. */
  function flush() {
    if (!draft) return
    release(draft)
    void send(draft)
  }

  watch(
    readDish,
    (dish) => {
      if (dish && draft?.dishId === dish.id) {
        if (draft.saving === 0) settle(draft, dish.scale)
        return
      }
      flush()
      draft = null
      if (!dish) return
      draft = drafts.get(dish.id) ?? { dishId: dish.id, scale: dish.scale, sent: dish.scale, dirty: false, held: false, saving: 0 }
      drafts.set(dish.id, draft)
      if (draft.saving === 0) draft.sent = dish.scale
      show(draft, draft.sent)
    },
    { immediate: true },
  )
  onBeforeUnmount(flush)

  return { scale, change, hold, flush }
}
