import { computed, shallowRef } from 'vue'

/** What the history records: how to copy the state, put a copy back, and tell whether a copy is what is there now. */
export interface Recorded<S> {
  capture: () => S
  restore: (kept: S) => void
  isSame: (kept: S) => boolean
}

interface Entry<S> {
  before: S
  /** The thing on screen the change touched. */
  target?: string
  /** The field being typed in, while more typing still belongs to this change. */
  field?: string
  typed: boolean
}

/** Every change since the start, undone one at a time. */
export function createEditHistory<S>({ capture, restore, isSame }: Recorded<S>) {
  const entries = shallowRef<Entry<S>[]>([])
  const findLast = () => entries.value[entries.value.length - 1]
  const push = (entry: Entry<S>) => (entries.value = [...entries.value, entry])
  const pop = () => (entries.value = entries.value.slice(0, -1))

  const changes = computed(() => {
    const last = findLast()
    return entries.value.length - (last?.field !== undefined && isSame(last.before) ? 1 : 0)
  })

  /** Ends the typing that is going on; a last change that left things as they were is no change. */
  function settle() {
    const last = findLast()
    if (!last) return
    if (isSame(last.before)) return void pop()
    if (last.field === undefined) return
    last.field = undefined
    entries.value = [...entries.value]
  }

  function change<T>(apply: () => T, target?: string): T {
    settle()
    const before = capture()
    const result = apply()
    if (!isSame(before)) push({ before, target, typed: false })
    return result
  }

  /** Records a change that typing in `field` then belongs to, such as an empty line just added. */
  function start<T>(field: string, apply: () => T, target?: string): T {
    settle()
    const before = capture()
    const result = apply()
    push({ before, field, target, typed: false })
    return result
  }

  /** Applies typing; `apply` gets the state from before this field's change began. */
  function type(field: string, apply: (before: S) => void, target?: string) {
    let last = findLast()
    if (last?.field !== field) {
      settle()
      last = { before: capture(), field, target, typed: false }
      push(last)
    }
    last.typed = true
    apply(last.before)
  }

  function leave(field: string) {
    if (findLast()?.field === field) settle()
  }

  /** Puts back what was there before the last change; null when there is none. */
  function undo() {
    settle()
    const last = findLast()
    if (!last) return null
    pop()
    restore(last.before)
    return { target: last.target }
  }

  return {
    changes,
    change,
    start,
    type,
    leave,
    settle,
    undo,
    isTyping: () => findLast()?.field !== undefined && findLast()!.typed,
    clear: () => void (entries.value = []),
  }
}
