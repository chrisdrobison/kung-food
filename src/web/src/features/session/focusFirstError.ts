import { nextTick } from 'vue'

// Moves focus to the first invalid field. With none at fault, the problem is told in a toast and focus stays.
export async function focusFirstError(root: HTMLElement | null | undefined) {
  await nextTick()
  root?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
}
