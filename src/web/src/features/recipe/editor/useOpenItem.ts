import { inject, nextTick, provide, shallowRef, type InjectionKey } from 'vue'
import type { OpenKind, RecipeEditor } from './recipeEditor'

export interface ItemRef {
  kind: OpenKind
  key: string
}

/** Which one item of the editor is open, and where focus goes as items open, close and go. */
export function provideOpenItem(editor: RecipeEditor, root: () => HTMLElement | null, initial: ItemRef | null) {
  const current = shallowRef<ItemRef | null>(initial)

  const findItem = (key: string) => root()?.querySelector<HTMLElement>(`[data-item="${key}"]`)

  async function focusOpenField(key: string) {
    await nextTick()
    findItem(key)?.querySelector<HTMLElement>('[data-open-item] :is(input, textarea)')?.focus()
  }

  /** Closes what is open, dropping it when it is new and blank, and leaves focus alone. */
  function dismiss() {
    const was = current.value
    if (!was) return
    current.value = null
    editor.discardIfBlank(was.kind, was.key)
  }

  async function close() {
    const was = current.value
    if (!was) return
    const list = findItem(was.key)?.closest<HTMLElement>('[data-editor-list]')
    const items = [...(list?.querySelectorAll<HTMLElement>('[data-item]') ?? [])]
    const after = was.kind.endsWith('heading') ? items[items.findIndex((item) => item.dataset.item === was.key) + 1]?.dataset.item : undefined
    dismiss()
    await nextTick()
    const row = [was.key, after].map((key) => key && findItem(key)?.querySelector<HTMLElement>('[data-row]')).find(Boolean) as HTMLElement | undefined
    ;(row ?? list?.querySelector<HTMLElement>('[data-add]'))?.focus()
  }

  async function openItem(kind: OpenKind, key: string) {
    if (current.value?.key !== key) {
      dismiss()
      current.value = { kind, key }
    }
    await focusOpenField(key)
  }

  /** Opens what `create` adds, after closing what was open. */
  async function openNew(kind: OpenKind, create: () => string | undefined) {
    dismiss()
    const key = create()
    if (key === undefined) return
    current.value = { kind, key }
    await focusOpenField(key)
  }

  /** Removes an item and focuses the next row, else the previous one, else the list's Add button. */
  async function remove(key: string, apply: () => void) {
    const list = findItem(key)?.closest<HTMLElement>('[data-editor-list]')
    const listItems = () => [...(list?.querySelectorAll<HTMLElement>('[data-item]') ?? [])]
    const at = listItems().findIndex((item) => item.dataset.item === key)
    current.value = null
    apply()
    await nextTick()
    const left = listItems()
    const target = (left[at] ?? left[at - 1])?.querySelector<HTMLElement>('[data-row]')
    ;(target ?? list?.querySelector<HTMLElement>('[data-add]'))?.focus()
  }

  const open = {
    current,
    isOpen: (key: string) => current.value?.key === key,
    openItem,
    openNew,
    dismiss,
    close,
    remove,
  }
  provide(openItemKey, open)
  return open
}

export type OpenItems = ReturnType<typeof provideOpenItem>

const openItemKey: InjectionKey<OpenItems> = Symbol('open editor item')

export const useOpenItem = () => inject(openItemKey)!
