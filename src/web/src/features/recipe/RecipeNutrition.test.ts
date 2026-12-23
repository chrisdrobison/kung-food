import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { NutritionDetail } from '@/api'
import { mountApp } from '@/test/mountApp'
import { stubContainerWidth } from '@/test/containerWidth'
import RecipePanels from './RecipePanels.vue'
import RecipeNutrition from './RecipeNutrition.vue'
import type { Recipe, UnitView, WeightUnit } from './recipeModel'

const one = { numerator: 1, denominator: 1 }
const makeNutrient = (key: string, shown: string, partial = false) => ({ key, amount: one, shown, partial })

const makeNutrition = (changes: Partial<NutritionDetail> = {}): NutritionDetail => ({
  basis: 'serving',
  servings: { numerator: 4, denominator: 1 },
  counted: 9,
  lines: 12,
  notCounted: [],
  nutrients: [
    makeNutrient('calories', '240'),
    makeNutrient('fat', '12'),
    makeNutrient('saturatedFat', '2.5'),
    makeNutrient('carbohydrate', '30'),
    makeNutrient('fiber', '3', true),
    makeNutrient('sugars', '2', true),
    makeNutrient('protein', '8'),
    makeNutrient('sodium', '480'),
  ],
  ...changes,
})

let mounted: { unmount(): void } | undefined
afterEach(() => {
  mounted?.unmount()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

function mountSection(detail: NutritionDetail, notCounted: string[] = []) {
  const wrapper = mountApp(() => h(RecipeNutrition, { nutrition: detail, notCounted }))
  mounted = wrapper
  const text = (selector: string) => wrapper.root.querySelector(selector)?.textContent?.trim()
  const findAllRows = () => [...wrapper.root.querySelectorAll<HTMLElement>('[data-nutrient]')]
  return { wrapper, text, findAllRows }
}

const info = () => document.body.querySelector<HTMLElement>('[data-info-content]')
async function openInfo(wrapper: { root: HTMLElement }) {
  wrapper.root.querySelector<HTMLButtonElement>('button[data-info]')!.click()
  await flushPromises()
}

async function openNutritionTab(wrapper: { root: HTMLElement }) {
  const tab = [...wrapper.root.querySelectorAll<HTMLElement>('[role="tab"]')].find((t) => t.textContent?.includes('Nutrition'))!
  tab.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, button: 0 }))
  await flushPromises()
}

describe('RecipeNutrition', () => {
  it('says what the numbers are for and how many ingredients are in them', () => {
    expect(mountSection(makeNutrition()).text('[data-nutrition-basis]')).toBe('Per serving, from 9 of 12 ingredients.')
    mounted?.unmount()
    expect(mountSection(makeNutrition({ basis: 'recipe', servings: undefined })).text('[data-nutrition-basis]')).toBe('Whole recipe, from 9 of 12 ingredients.')
  })

  it('lists each nutrient with its amount and unit, calories with none, the three sub-nutrients indented', () => {
    const { findAllRows } = mountSection(makeNutrition())

    expect(findAllRows().map((row) => row.querySelector('dt')!.textContent)).toEqual(['Calories', 'Fat', 'Saturated fat', 'Carbohydrate', 'Fiber', 'Sugars', 'Protein', 'Sodium'])
    const amount = (key: string) => findAllRows().find((row) => row.dataset.nutrient === key)!.querySelector('dd')!.textContent
    expect(amount('calories')).toBe('240')
    expect(amount('fat')).toBe('12 g')
    expect(amount('saturatedFat')).toBe('2.5 g')
    expect(amount('sodium')).toBe('480 mg')
    expect(findAllRows().filter((row) => row.classList.contains('pl-4')).map((row) => row.dataset.nutrient)).toEqual(['saturatedFat', 'fiber', 'sugars'])
  })

  it('shows a partial value as ≥ with the name "at least"', () => {
    const { findAllRows } = mountSection(makeNutrition())
    const sugars = findAllRows().find((row) => row.dataset.nutrient === 'sugars')!.querySelector('dd')!

    expect(sugars.querySelector('[aria-hidden="true"]')!.textContent).toBe('≥ 2 g')
    expect(sugars.querySelector('.sr-only')!.textContent).toBe('at least 2 g')
  })

  it('keeps the estimate, the lines not counted and what ≥ means in the info, not on the page', async () => {
    const { wrapper } = mountSection(makeNutrition({ notCounted: ['a', 'b'] }), ['salt to taste', '1 cup dragon scales'])
    expect(info()).toBeNull()

    await openInfo(wrapper)

    expect(info()!.textContent).toContain('An estimate, worked out from the weight of each ingredient')
    expect(info()!.textContent).toContain('Not counted, because')
    expect([...info()!.querySelectorAll('[data-nutrition-not-counted] li')].map((item) => item.textContent)).toEqual(['salt to taste', '1 cup dragon scales'])
    expect(info()!.textContent).toContain('≥ means at least this much: some ingredients have no figure for it.')
  })

  it('leaves out the not counted list and the ≥ note when every line counts and no value is partial', async () => {
    const { wrapper } = mountSection(makeNutrition({ nutrients: [makeNutrient('calories', '240')] }))

    await openInfo(wrapper)

    expect(info()!.textContent).not.toContain('Not counted')
    expect(info()!.textContent).not.toContain('≥')
  })
})

describe('the Nutrition panel of a recipe', () => {
  beforeEach(() => {
    stubContainerWidth(1200)
  })

  const makeRecipe = (changes: Partial<Recipe>): Recipe => ({
    id: 'r',
    title: 'Pancakes',
    source: null,
    imported: null,
    edits: 0,
    groups: [{ id: 'g', title: null, ingredients: [{ id: 'salt', text: 'salt to taste', food: null, note: null, quantity: null }] }],
    stepGroups: [{ id: 's', title: null, steps: [{ id: 'step', text: 'Stir.', links: [] }] }],
    notes: [],
    tags: [],
    ...changes,
  })

  async function mountPanels(value: Recipe, show = true) {
    const scale = ref('1')
    const units = ref<UnitView>('us')
    const weightUnit = ref<WeightUnit>('g')
    const wrapper = mountApp(() =>
      h(RecipePanels, {
        recipe: value,
        nutrition: show,
        scale: scale.value,
        units: units.value,
        weightUnit: weightUnit.value,
        'onUpdate:scale': (next: string) => (scale.value = next),
        'onUpdate:units': (next: UnitView) => (units.value = next),
        'onUpdate:weightUnit': (next: WeightUnit) => (weightUnit.value = next),
      }),
    )
    mounted = wrapper
    await flushPromises()
    return wrapper
  }

  it('is a Nutrition tab beside Instructions, with the texts of the lines not counted in the info', async () => {
    const wrapper = await mountPanels(makeRecipe({ nutrition: makeNutrition({ notCounted: ['salt'] }) }))

    expect([...wrapper.root.querySelectorAll('[role="tab"]')].map((tab) => tab.textContent?.trim())).toEqual(['Instructions', 'Nutrition'])
    await openNutritionTab(wrapper)
    await openInfo(wrapper)
    expect(info()!.textContent).toContain('salt to taste')
  })

  it('has no Nutrition tab when the recipe has no nutrition, or the page is not meant to show it', async () => {
    expect((await mountPanels(makeRecipe({}))).root.querySelector('[role="tab"]')).toBeNull()
    mounted?.unmount()
    expect((await mountPanels(makeRecipe({ nutrition: makeNutrition() }), false)).root.querySelector('[data-nutrition]')).toBeNull()
  })
})
