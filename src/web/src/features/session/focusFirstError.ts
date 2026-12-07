import { nextTick } from 'vue'

// Moves focus to the first invalid field, or to the form-level alert when no field is at fault.
export async function focusFirstError(root: HTMLElement | null | undefined) {
  await nextTick()
  const target = root?.querySelector<HTMLElement>('[aria-invalid="true"]') ?? root?.querySelector<HTMLElement>('[role="alert"]')
  if (!target) return
  if (!target.matches('input, textarea, select')) target.tabIndex = -1
  target.focus()
}
