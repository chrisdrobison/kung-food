import { flushPromises } from '@vue/test-utils'
import { nextTick } from 'vue'

export const settleEditor = async () => {
  await flushPromises()
  await nextTick()
}

/** The button with exactly this accessible name: its `aria-label`, else its text. */
export const findNamedButton = (root: ParentNode, name: string | RegExp) =>
  [...root.querySelectorAll('button')].find((button) => {
    const label = button.getAttribute('aria-label') ?? button.textContent?.trim() ?? ''
    return typeof name === 'string' ? label === name : name.test(label)
  })

export async function pressButton(root: ParentNode, name: string | RegExp) {
  const button = findNamedButton(root, name)
  if (!button) throw new Error(`No button named ${name}`)
  button.focus()
  button.click()
  await settleEditor()
  return button
}

export const findRowNames = (root: ParentNode) => [...root.querySelectorAll('[data-row]')].map((row) => row.getAttribute('aria-label') ?? '')

/** Opens a closed row by its name, such as "Edit 4 garlic". */
export const openRow = (root: ParentNode, name: string | RegExp) => pressButton(root, name)

export const findField = <T extends HTMLElement = HTMLInputElement>(root: ParentNode, name: string) => root.querySelector<T>(`[name="${name}"]`)!

export async function typeInto(field: HTMLInputElement | HTMLTextAreaElement, value: string) {
  field.focus()
  field.value = value
  field.dispatchEvent(new Event('input', { bubbles: true }))
  await settleEditor()
}

export async function pressKey(target: Element, key: string, init: KeyboardEventInit = {}) {
  target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }))
  await settleEditor()
}

export const findBarWords = (root: ParentNode) => root.querySelector('[data-editor-bar]')!.textContent ?? ''

export const findAnnouncement = (root: ParentNode) => root.querySelector('[data-editor-announcement]')!.textContent?.trim()
