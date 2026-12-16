import { expect, vi } from 'vitest'

const key = (target: Element, name: string) =>
  target.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }))

export const menuButton = (root: ParentNode, label: string) => root.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)

export const menuEntries = () => [...document.body.querySelectorAll<HTMLElement>('[role="menuitem"],[role="menuitemcheckbox"]')]

export const entryNamed = (name: string) => menuEntries().find((entry) => entry.textContent?.trim() === name)

export async function openMenu(trigger: HTMLElement) {
  trigger.focus()
  key(trigger, 'Enter')
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')!.contains(document.activeElement)).toBe(true))
}

export async function chooseFromMenu(trigger: HTMLElement, name: string) {
  await openMenu(trigger)
  entryNamed(name)!.click()
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
}

export const mealMenuButton = (row: ParentNode) => row.querySelector<HTMLButtonElement>('button[aria-label^="More for "]')!

export const chooseFromMealMenu = (row: ParentNode, name: string) => chooseFromMenu(mealMenuButton(row), name)

export async function closeMenu() {
  key(document.activeElement ?? document.body, 'Escape')
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
}

export async function menuEntriesOf(trigger: HTMLElement) {
  await openMenu(trigger)
  const entries = menuEntries()
  await closeMenu()
  return entries
}
