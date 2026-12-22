import { flushPromises } from '@vue/test-utils'
import { expect, vi } from 'vitest'
import { chooseFromMenu } from './menus'

export const findUnitsButton = (root: ParentNode) => root.querySelector<HTMLButtonElement>('[data-units-menu]')!
export const findScaleMenuButton = (root: ParentNode) => root.querySelector<HTMLButtonElement>('[data-scale-menu]')!

export const findServingsField = (root: ParentNode) => root.querySelector<HTMLInputElement>('input[name="servings"]')
export const readScaleWords = (root: ParentNode) => root.querySelector('[data-scale-words]')?.textContent?.replace(/\s+/g, ' ').trim()

/** Chooses US, Metric, Grams or Ounces on the recipe page. */
export async function chooseUnits(root: ParentNode, label: string) {
  await chooseFromMenu(findUnitsButton(root), label)
  await vi.waitFor(() => expect(findUnitsButton(root).textContent!.trim()).toBe(label))
}

/** Chooses a factor that the recipe is not at yet from the menu on the recipe page. */
export async function chooseFactor(root: ParentNode, label: string) {
  await chooseFromMenu(findScaleMenuButton(root), label)
  await vi.waitFor(() => expect(readScaleWords(root) ?? '1×').toContain(label))
  await flushPromises()
}
