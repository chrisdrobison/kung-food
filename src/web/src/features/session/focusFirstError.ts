import { nextTick } from 'vue'

/** Focuses the first invalid field, if any. */
export async function focusFirstError(root: HTMLElement | null | undefined) {
  await nextTick()
  root?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
}
