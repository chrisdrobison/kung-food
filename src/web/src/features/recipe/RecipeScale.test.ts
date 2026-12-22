import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createExactQuantity, findUnit, createRational, toTaste, type Quantity } from '@/kitchen'
import { mountApp } from '@/test/mountApp'
import RecipeScale from './RecipeScale.vue'
import { describeShownIngredient, parseScale, type Ingredient, type IngredientGroup } from './recipeModel'
import { findDialog } from '@/test/queries'

const makeLine = (id: string, text: string, quantity: Quantity | null): Ingredient => ({ id, text, food: null, note: null, quantity })
const chicken = makeLine('chicken', '1 1/2 lb chicken thighs', createExactQuantity(createRational(3n, 2n), findUnit('lb')))
const stock = makeLine('stock', '1 cup chicken stock', createExactQuantity(createRational(1n), findUnit('cup')))
const eggs = makeLine('eggs', '2 eggs', createExactQuantity(createRational(2n)))
const makeWithWeight = (ingredient: Ingredient, weight: Ingredient['weight']): Ingredient => ({ ...ingredient, weight })
const largeEggs = makeLine('large-eggs', '3 large eggs', createExactQuantity(createRational(3n)))
const breasts = makeLine('breasts', '2 chicken breasts', createExactQuantity(createRational(2n)))
const flour = makeLine('flour', '2 cups all-purpose flour', createExactQuantity(createRational(2n), findUnit('cup')))
const broth = makeLine('broth', '1 cup broth', createExactQuantity(createRational(1n), findUnit('cup')))
const salt = makeLine('salt', 'salt to taste', toTaste())
const makeGroups = (...ingredients: Ingredient[]): IngredientGroup[] => [{ id: 'g', title: null, ingredients }]

function mountScale(recipe: IngredientGroup[]) {
  const scale = ref('1')
  mountApp(() => [
    h(RecipeScale, { modelValue: scale.value, 'onUpdate:modelValue': (value: string) => (scale.value = value), groups: recipe }),
    h('ul', recipe.flatMap((group) => group.ingredients).map((ingredient) => h('li', { 'data-shown': ingredient.id }, describeShownIngredient(ingredient, parseScale(scale.value), 'us').text))),
  ])
  return scale
}

const opener = () => document.body.querySelector<HTMLButtonElement>('[data-scale-from]')
const shown = (id: string) => document.body.querySelector(`[data-shown="${id}"]`)!.textContent
const labelled = (selector: string) => findDialog()!.querySelector<HTMLElement>(selector)!
const buttons = () => [...findDialog()!.querySelectorAll('button')].map((button) => button.textContent!.trim())
const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((candidate) => candidate.textContent!.trim() === label)!

async function openDialog() {
  opener()!.click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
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
    mountScale(makeGroups(makeLine('a', 'a little oil', null), salt))

    expect(opener()).toBeNull()
  })

  it('is offered when one line has an amount, under the Scale choices', () => {
    mountScale(makeGroups(salt, eggs))

    expect(opener()!.textContent).toContain('Scale from what you have')
  })

  it('scales exactly: 2.3 lb for 1 1/2 lb is 23/15, and the other lines follow', async () => {
    const scale = mountScale(makeGroups(chicken, stock))
    await openDialog()
    await type('2.3')

    expect(findDialog()!.textContent).toContain('Scales the recipe by about 1½× (23/15).')
    expect(buttons()).toEqual(['Cancel', 'Round to 1½×', 'Scale exactly'])

    button('Scale exactly').click()
    await flushPromises()

    expect(scale.value).toBe('23/15')
    expect(shown('chicken')).toBe('2 lb + 5 oz')
    expect(shown('stock')).toBe('1½ cups')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('rounds to the multiplier offered', async () => {
    const scale = mountScale(makeGroups(chicken, stock))
    await openDialog()
    await type('2.3')

    button('Round to 1½×').click()
    await flushPromises()

    expect(scale.value).toBe('3/2')
  })

  it('says the multiplier with the same glyphs the page uses', async () => {
    mountScale(makeGroups(makeLine('a', '3 cups flour', createExactQuantity(createRational(3n), findUnit('cup')))))
    await openDialog()
    await type('1.05')

    expect(buttons()).toEqual(['Cancel', 'Round to ⅓×', 'Scale exactly'])
  })

  it('has a plain Scale when nothing is offered, and says an exact factor without "about"', async () => {
    const scale = mountScale(makeGroups(chicken))
    await openDialog()
    await type('3')

    expect(findDialog()!.textContent).toContain('Scales the recipe by 2×.')
    expect(buttons()).toEqual(['Cancel', 'Scale'])

    button('Scale').click()
    await flushPromises()
    expect(scale.value).toBe('2')
  })

  it('lists the lines as written, in order, with the first chosen', async () => {
    mountScale(makeGroups(chicken, salt, stock, eggs))
    await openDialog()

    const select = labelled('select[name="ingredient"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['1 1/2 lb chicken thighs', '1 cup chicken stock', '2 eggs'])
    expect(select.value).toBe('chicken')
  })

  it('offers the weight units for a weight line, starting on the line own unit', async () => {
    mountScale(makeGroups(chicken))
    await openDialog()

    const select = labelled('select[name="unit"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['oz', 'lb', 'g', 'kg'])
    expect(select.value).toBe('lb')
  })

  it('offers the volume units for a volume line, and follows the line chosen', async () => {
    mountScale(makeGroups(chicken, stock))
    await openDialog()
    await pick('select[name="ingredient"]', 'stock')

    const select = labelled('select[name="unit"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['tsp', 'tbsp', 'cup', 'fl oz', 'mL', 'L', 'oz', 'lb', 'g', 'kg'])
    expect(select.value).toBe('cup')
  })

  it('scales from grams for a line in pounds', async () => {
    const scale = mountScale(makeGroups(chicken))
    await openDialog()
    await pick('select[name="unit"]', 'g')
    await type('1000')

    button('Round to 1½×').click()
    await flushPromises()

    expect(scale.value).toBe('3/2')
  })

  it('starts a count on count and scales as before, with no weight field', async () => {
    const scale = mountScale(makeGroups(eggs))
    await openDialog()

    const select = labelled('select[name="unit"]') as HTMLSelectElement
    expect([...select.options].map((option) => option.textContent)).toEqual(['count', 'oz', 'lb', 'g', 'kg'])
    expect(select.value).toBe('')
    expect(findDialog()!.querySelector('input[name="each"]')).toBeNull()

    await type('3')
    button('Scale').click()
    await flushPromises()
    expect(scale.value).toBe('3/2')
  })

  it.each(['abc', '0', '-2', '1/0'])('says "%s" is not an amount, and Scale does nothing', async (typed) => {
    const scale = mountScale(makeGroups(chicken))
    await openDialog()
    await type(typed)

    expect(findDialog()!.textContent).toContain('Enter an amount above zero, such as 2.3 or 1 1/2.')
    expect(findDialog()!.textContent).not.toContain('Scales the recipe')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it.each(['151', '0.01'])('refuses %s lb for 1 1/2 lb as past 100 times or a hundredth', async (typed) => {
    const scale = mountScale(makeGroups(chicken))
    await openDialog()
    await type(typed)

    expect(findDialog()!.textContent).toContain('That is more than 100 times the recipe, or less than a hundredth of it.')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it('shows no error and no result before anything is typed', async () => {
    mountScale(makeGroups(chicken))
    await openDialog()

    expect(findDialog()!.textContent).not.toContain('Enter an amount')
    expect(findDialog()!.textContent).not.toContain('Scales the recipe')
  })

  it('leaves the scale alone on Cancel', async () => {
    const scale = mountScale(makeGroups(chicken))
    await openDialog()
    await type('3')

    button('Cancel').click()
    await flushPromises()

    expect(scale.value).toBe('1')
  })

  describe('from a weight, for a count or a volume line', () => {
    const says = () => findDialog()!.querySelector('[data-scale-from-says]')!.textContent!.replace(/\s+/g, ' ').trim()
    const each = () => findDialog()!.querySelector('input[name="each"]') as HTMLInputElement | null

    async function typeEach(value: string) {
      each()!.value = value
      each()!.dispatchEvent(new Event('input'))
      await flushPromises()
    }

    it('uses the line weight, with ~ and an accessible name for a USDA estimate', async () => {
      mountScale(makeGroups(makeWithWeight(largeEggs, { grams: createRational(150n) })))
      await openDialog()
      await pick('select[name="unit"]', 'g')
      await type('225')

      expect(says()).toBe("Scales the recipe by 1½×, taking the recipe's amount as ~150 g.")
      expect(findDialog()!.querySelector('[data-scale-from-says] [role="img"]')!.getAttribute('aria-label')).toBe('about 150 g, estimated')
      expect(findDialog()!.querySelector('input[name="each"]')).toBeNull()
    })

    it('shows the weight in ounces for a volume line, and offers to round', async () => {
      mountScale(makeGroups(makeWithWeight(flour, { grams: createRational(250n) })))
      await openDialog()
      await pick('select[name="unit"]', 'oz')
      await type('9')

      expect(says()).toContain("taking the recipe's amount as ~9 oz")
      expect(buttons()).toEqual(['Cancel', 'Round to 1×', 'Scale exactly'])
    })

    it('shows a household weight with no ~', async () => {
      mountScale(makeGroups(makeWithWeight(largeEggs, { grams: createRational(180n), source: 'household' })))
      await openDialog()
      await pick('select[name="unit"]', 'g')
      await type('270')

      expect(says()).toBe("Scales the recipe by 1½×, taking the recipe's amount as 180 g.")
      expect(findDialog()!.querySelector('[data-scale-from-says] [role="img"]')).toBeNull()
    })

    it('asks what one weighs when the line has no weight, then scales and offers', async () => {
      const scale = mountScale(makeGroups(breasts))
      await openDialog()
      await pick('select[name="unit"]', 'lb')
      await type('2.3')

      expect(findDialog()!.textContent).toContain('What one weighs')
      expect(findDialog()!.querySelector('[data-field-suffix]')!.textContent).toBe('lb')
      expect(findDialog()!.querySelector('[data-scale-from-says]')).toBeNull()

      await typeEach('3/4')

      expect(says()).toBe('Scales the recipe by about 1½× (23/15).')
      expect(buttons()).toEqual(['Cancel', 'Round to 1½×', 'Scale exactly'])
      button('Round to 1½×').click()
      await flushPromises()
      expect(scale.value).toBe('3/2')
    })

    it('names the volume unit in the field and takes the chosen weight unit as its suffix', async () => {
      mountScale(makeGroups(broth))
      await openDialog()
      await pick('select[name="unit"]', 'g')

      expect(findDialog()!.textContent).toContain('What 1 cup weighs')
      expect(findDialog()!.querySelector('[data-field-suffix]')!.textContent).toBe('g')
    })

    it.each(['abc', '0', '-1'])('says "%s" is not a weight, and Scale does nothing', async (typed) => {
      const scale = mountScale(makeGroups(breasts))
      await openDialog()
      await pick('select[name="unit"]', 'lb')
      await type('2.3')
      await typeEach(typed)

      expect(findDialog()!.textContent).toContain('Enter a weight above zero, such as 8 or 1/2.')
      expect(findDialog()!.querySelector('[data-scale-from-says]')).toBeNull()
      expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
      expect(scale.value).toBe('1')
    })

    it('keeps the line unit for a count with a weight on file when count is chosen', async () => {
      const scale = mountScale(makeGroups(makeWithWeight(breasts, { grams: createRational(300n) })))
      await openDialog()
      await type('3')

      expect(findDialog()!.textContent).toContain('Scales the recipe by 1½×.')
      expect(findDialog()!.textContent).not.toContain('taking')
      button('Scale').click()
      await flushPromises()
      expect(scale.value).toBe('3/2')
    })

    it('offers only the weight units for a weight line', async () => {
      mountScale(makeGroups(chicken))
      await openDialog()

      const select = labelled('select[name="unit"]') as HTMLSelectElement
      expect([...select.options].map((option) => option.textContent)).toEqual(['oz', 'lb', 'g', 'kg'])
    })
  })
})
