import { expect, vi } from 'vitest'

const pressKey = (target: Element, name: string) =>
  target.dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }))

export const findMenuButton = (root: ParentNode, label: string) => root.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)

export const findMenuEntries = () => [...document.body.querySelectorAll<HTMLElement>('[role="menuitem"],[role="menuitemcheckbox"]')]

export const findEntryNamed = (name: string) => findMenuEntries().find((entry) => entry.textContent?.trim() === name)

export async function openMenu(trigger: HTMLElement) {
  trigger.focus()
  pressKey(trigger, 'Enter')
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')!.contains(document.activeElement)).toBe(true))
}

export async function chooseFromMenu(trigger: HTMLElement, name: string) {
  await openMenu(trigger)
  findEntryNamed(name)!.click()
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
}

export const findMealMenuButton = (row: ParentNode) => row.querySelector<HTMLButtonElement>('button[aria-label^="More for "]')!

export const chooseFromMealMenu = (row: ParentNode, name: string) => chooseFromMenu(findMealMenuButton(row), name)

export async function closeMenu() {
  pressKey(document.activeElement ?? document.body, 'Escape')
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
}

export async function readMenuEntries(trigger: HTMLElement) {
  await openMenu(trigger)
  const entries = findMenuEntries()
  await closeMenu()
  return entries
}
