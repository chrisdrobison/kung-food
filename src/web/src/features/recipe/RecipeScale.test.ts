import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { exact, findUnit, ratio, toTaste, type Quantity } from '@/kitchen'
import { mountApp } from '@/test/mountApp'
import RecipeScale from './RecipeScale.vue'
import { ingredientShown, parseScale, type Ingredient, type IngredientGroup } from './recipeView'

const line = (id: string, text: string, quantity: Quantity | null): Ingredient => ({ id, text, food: null, note: null, quantity })
const chicken = line('chicken', '1 1/2 lb chicken thighs', exact(ratio(3n, 2n), findUnit('lb')))
const stock = line('stock', '1 cup chicken stock', exact(ratio(1n), findUnit('cup')))
const eggs = line('eggs', '2 eggs', exact(ratio(2n)))
const salt = line('salt', 'salt to taste', toTaste())
const groups = (...ingredients: Ingredient[]): IngredientGroup[] => [{ id: 'g', title: null, ingredients }]

function mountScale(recipe: IngredientGroup[]) {
  const scale = ref('1')
  mountApp(() => [
    h(RecipeScale, { modelValue: scale.value, 'onUpdate:modelValue': (value: string) => (scale.value = value), groups: recipe }),
    h('ul', recipe.flatMap((group) => group.ingredients).map((ingredient) => h('li', { 'data-shown': ingredient.id }, ingredientShown(ingredient, parseScale(scale.value), 'us').text))),
  ])
  return scale
}

const opener = () => document.body.querySelector<HTMLButtonElement>('[data-scale-from]')
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const shown = (id: string) => document.body.querySelector(`[data-shown="${id}"]`)!.textContent
const labelled = (selector: string) => dialog()!.querySelector<HTMLElement>(selector)!
const buttons = () => [...dialog()!.querySelectorAll('button')].map((button) => button.textContent!.trim())
const button = (label: string) => [...dialog()!.querySelectorAll('button')].find((candidate) => candidate.textContent!.trim() === label)!

async function openDialog() {
  opener()!.click()
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
}

async function type(value: string) {
  const field = labelled('input[name="amount"]') as HTMLInputElement
  field.value = value
  field.dispatchEvent(new Event('input'))
  await flushPromises()
}

async function pick(selector: string, value: string) {
  const select = labelled(selector) as HTMLSelectElement
  select.value = value
  select.dispatchEvent(new Event('change'))
  await flushPromises()
}

describe('Scale from what you have', () => {
  it('is not offered when no line has an amount to scale from', () => {
    mountScale(groups(line('a', 'a little oil', null), salt))

    expect(opener()).toBeNull()
  })

  it('is offered when one line has an amount, under the Scale choices', () => {
    mountScale(groups(salt, eggs))

    expect(opener()!.textContent).toContain('Scale from what you have')
  })

  it('scales exactly: 2.3 lb for 1 1/2 lb is 23/15, and the other lines follow', async () => {
    const scale = mountScale(groups(chicken, stock))
    await openDialog()
    await type('2.3')

    expect(dialog()!.textContent).toContain('Scales the recipe by about 1½× (23/15).')
    expect(buttons()).toEqual(['Cancel', 'Round to 1½×', 'Scale exactly'])

    button('Scale exactly').click()
    await flushPromises()

    expect(scale.value).toBe('23/15')
    expect(shown('chicken')).toBe('2 lb + 5 oz')
    expect(shown('stock')).toBe('1½ cups')
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })

  it('rounds to the multiplier offered', async () => {
    const scale = mountScale(groups(chicken, stock))
    await openDialog()
    await type('2.3')

    button('Round to 1½×').click()
    await flushPromises()

    expect(scale.value).toBe('3/2')
  })

  it('says the multiplier with the same glyphs the page uses', async () => {
    mountScale(groups(line('a', '3 cups flour', exact(ratio(3n), findUnit('cup')))))
    await openDialog()
    await type('1.05')

    expect(buttons()).toEqual(['Cancel', 'Round to ⅓×', 'Scale exactly'])
  })

  it('has a plain Scale when nothing is offered, and says an exact factor without "about"', async () => {
    const scale = mountScale(groups(chicken))
    await openDialog()
    await type('3')

    expect(dialog()!.textContent).toContain('Scales the recipe by 2×.')
    expect(buttons()).toEqual(['Cancel', 'Scale'])

    button('Scale').click()
    await flushPromises()
    expect(scale.value).toBe('2')
  })

  it('lists the lines as written, in order, with the first chosen', async () => {
    mountScale(groups(chicken, salt, stock, eggs))
    await openDialog()

    const select = labelled('select[name="ingredient"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['1 1/2 lb chicken thighs', '1 cup chicken stock', '2 eggs'])
    expect(select.value).toBe('chicken')
  })

  it('offers the weight units for a weight line, starting on the line own unit', async () => {
    mountScale(groups(chicken))
    await openDialog()

    const select = labelled('select[name="unit"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['oz', 'lb', 'g', 'kg'])
    expect(select.value).toBe('lb')
  })

  it('offers the volume units for a volume line, and follows the line chosen', async () => {
    mountScale(groups(chicken, stock))
    await openDialog()
    await pick('select[name="ingredient"]', 'stock')

    const select = labelled('select[name="unit"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['tsp', 'tbsp', 'cup', 'fl oz', 'mL', 'L'])
    expect(select.value).toBe('cup')
  })

  it('scales from grams for a line in pounds', async () => {
    const scale = mountScale(groups(chicken))
    await openDialog()
    await pick('select[name="unit"]', 'g')
    await type('1000')

    button('Round to 1½×').click()
    await flushPromises()

    expect(scale.value).toBe('3/2')
  })

  it('has no unit for a count', async () => {
    const scale = mountScale(groups(eggs))
    await openDialog()

    expect(dialog()!.querySelector('select[name="unit"]')).toBeNull()

    await type('3')
    button('Scale').click()
    await flushPromises()
    expect(scale.value).toBe('3/2')
  })

  it.each(['abc', '0', '-2', '1/0'])('says "%s" is not an amount, and Scale does nothing', async (typed) => {
    const scale = mountScale(groups(chicken))
    await openDialog()
    await type(typed)

    expect(dialog()!.textContent).toContain('Enter an amount above zero, such as 2.3 or 1 1/2.')
    expect(dialog()!.textContent).not.toContain('Scales the recipe')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it.each(['151', '0.01'])('refuses %s lb for 1 1/2 lb as past 100 times or a hundredth', async (typed) => {
    const scale = mountScale(groups(chicken))
    await openDialog()
    await type(typed)

    expect(dialog()!.textContent).toContain('That is more than 100 times the recipe, or less than a hundredth of it.')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it('shows no error and no result before anything is typed', async () => {
    mountScale(groups(chicken))
    await openDialog()

    expect(dialog()!.textContent).not.toContain('Enter an amount')
    expect(dialog()!.textContent).not.toContain('Scales the recipe')
  })

  it('leaves the scale alone on Cancel', async () => {
    const scale = mountScale(groups(chicken))
    await openDialog()
    await type('3')

    button('Cancel').click()
    await flushPromises()

    expect(scale.value).toBe('1')
  })
})
