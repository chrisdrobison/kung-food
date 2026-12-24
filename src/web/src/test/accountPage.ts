import { expect, vi } from 'vitest'
import { clickElement } from './queries'
import type { mountRoutedApp } from './mountRoutedApp'

type Mounted = Awaited<ReturnType<typeof mountRoutedApp>>

/** Finds what the open side panel of the account page shows. */
export const findPanel = () => document.body.querySelector<HTMLElement>('[data-account-panel]')

/** Finds the open side panel as a whole, with its title and foot. */
export const findPanelFrame = () => findPanel()?.closest<HTMLElement>('[role="dialog"]') ?? null

/** Finds the yes or no dialog standing over the page or the panel. */
export const findAsk = () => [...document.body.querySelectorAll<HTMLElement>('[role="dialog"]')].find((dialog) => !dialog.querySelector('[data-account-panel]')) ?? null

/** Finds the person or row that opens a panel. */
export const findOpener = (app: Mounted, key: string) => app.root.querySelector<HTMLElement>(`[data-account-opens="${key}"]`)

/** Presses a person or a row and waits for its panel. */
export async function openPanel(app: Mounted, key: string) {
  await vi.waitFor(() => expect(findOpener(app, key)).not.toBeNull())
  findOpener(app, key)!.focus()
  clickElement(findOpener(app, key))
  await vi.waitFor(() => expect(findPanel()?.getAttribute('data-panel')).toBe(key))
  return findPanel()!
}

/** Presses Done and waits for the panel to close. */
export async function closePanel() {
  clickElement(findPanelFrame()!.querySelector('[data-panel-done]'))
  await vi.waitFor(() => expect(findPanel()).toBeNull())
}
