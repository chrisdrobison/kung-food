/** Finds the first of these in the open account panel, or else its Done button; for focus when what had it is gone. */
export function findPanelControl(...selectors: string[]) {
  const panel = document.querySelector('[data-account-panel]')
  for (const selector of selectors) {
    const found = panel?.querySelector<HTMLElement>(selector)
    if (found) return found
  }
  return document.querySelector<HTMLElement>('[data-panel-done]')
}
