import { h, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createExactQuantity, findUnit, createRational } from '@/kitchen'
import { mountApp } from '@/test/mountApp'
import RecipeScale from './RecipeScale.vue'
import { describeShownIngredient, parseScale, type IngredientGroup, type StepGroup } from './recipeModel'
import { formatFactor } from './servings'
import { findDialog } from '@/test/queries'

const flour: IngredientGroup[] = [{ id: 'g', title: null, ingredients: [{ id: 'flour', text: '2 cups flour', food: null, note: null, quantity: createExactQuantity(createRational(2n), findUnit('cup')) }] }]
const makeStepsOf = (...texts: string[]): StepGroup[] => [{ id: 's', title: null, steps: texts.map((text, index) => ({ id: `step-${index}`, text, links: [] })) }]
const cake = makeStepsOf('Preheat the oven.', 'Grease a 9-inch round cake pan.')

function mountScale(stepGroups: StepGroup[], groups: IngredientGroup[] = flour) {
  const scale = ref('1')
  mountApp(() => [
    h(RecipeScale, { modelValue: scale.value, 'onUpdate:modelValue': (value: string) => (scale.value = value), groups, stepGroups }),
    h('p', { 'data-shown': 'flour' }, groups[0]!.ingredients[0] ? describeShownIngredient(groups[0]!.ingredients[0], parseScale(scale.value), 'us').text : ''),
  ])
  return scale
}

const opener = () => document.body.querySelector<HTMLButtonElement>('[data-scale-to-pan]')
const field = (name: string) => findDialog()!.querySelector<HTMLInputElement>(`input[name="${name}"]`)!
const text = () => findDialog()!.textContent!.replace(/\s+/g, ' ')
const buttons = () => [...findDialog()!.querySelectorAll('button')].map((button) => button.textContent!.trim())
const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((candidate) => candidate.textContent!.trim() === label)!

async function openDialog() {
  opener()!.click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function type(name: string, value: string) {
  field(name).value = value
  field(name).dispatchEvent(new Event('input'))
  await flushPromises()
}

describe('Scale to your pan', () => {
  it('is offered beside Scale from what you have when the steps name a pan', () => {
    mountScale(cake)

    expect(opener()!.textContent).toContain('Scale to your pan')
    expect(document.body.querySelector('[data-scale-from]')).not.toBeNull()
  })

  it.each([
    ['names no pan size', makeStepsOf('Bake until golden.', 'Grease a baking pan.')],
    ['names a bundt pan', makeStepsOf('Grease a 10-inch bundt pan.')],
    ['names a muffin tin', makeStepsOf('Fill a 12-cup muffin tin.')],
    ['has no steps', []],
  ])('is not offered when the recipe %s', (_name, steps) => {
    mountScale(steps)

    expect(opener()).toBeNull()
  })

  it('is offered with no line to scale from, and Scale from what you have is not', () => {
    mountScale(cake, [{ id: 'g', title: null, ingredients: [] }])

    expect(opener()).not.toBeNull()
    expect(document.body.querySelector('[data-scale-from]')).toBeNull()
  })

  it('fills in the recipe pan from the steps, says how it read it, and leaves yours empty', async () => {
    mountScale(cake)
    await openDialog()

    expect(field('recipe-pan').value).toBe('9 in round')
    expect(text()).toContain("Recipe's pan")
    expect(text()).toContain('Round, 9 in across')
    expect(field('your-pan').value).toBe('')
    expect(text()).not.toContain('Scales the recipe')
  })

  it('scales round to rectangle exactly: 9x13 is 5876/3195, offered as 2×', async () => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', '9x13')

    expect(text()).toContain('Rectangle, 9 × 13 in')
    expect(text()).toContain(`Scales the recipe by ${formatFactor(createRational(5876n, 3195n))}. Keep the oven`)
    expect(text()).toContain('Keep the oven temperature and check doneness early.')
    expect(buttons()).toEqual(['Cancel', 'Round to 2×', 'Scale exactly'])

    button('Scale exactly').click()
    await flushPromises()
    expect(scale.value).toBe('5876/3195')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('rounds to the multiplier offered', async () => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', '9x13')

    button('Round to 2×').click()
    await flushPromises()

    expect(scale.value).toBe('2')
    expect(document.body.querySelector('[data-shown="flour"]')!.textContent).toBe('4 cups')
  })

  it('reads the recipe pan as edited', async () => {
    const scale = mountScale(cake)
    await openDialog()
    await type('recipe-pan', '8 in square')
    await type('your-pan', '9x13')

    expect(text()).toContain('Square, 8 in')
    expect(text()).toContain(`Scales the recipe by ${formatFactor(createRational(117n, 64n))}.`)
    button('Round to 2×').click()
    await flushPromises()
    expect(scale.value).toBe('2')
  })

  it('has a plain Scale when nothing is offered', async () => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', '12 in')

    expect(text()).toContain(`Scales the recipe by ${formatFactor(createRational(16n, 9n))}.`)
    expect(buttons()).toEqual(['Cancel', 'Scale'])
    button('Scale').click()
    await flushPromises()
    expect(scale.value).toBe('16/9')
  })

  it.each(['big', '0', '9x0'])('says "%s" is not a pan, and Scale does nothing', async (typed) => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', typed)

    expect(text()).toContain('Write a pan as 9x13, 8 in square or 23 cm round.')
    expect(text()).not.toContain('Scales the recipe')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it('says so when the recipe pan is cleared', async () => {
    mountScale(cake)
    await openDialog()
    await type('your-pan', '9x13')
    await type('recipe-pan', '')

    expect(text()).toContain('Write a pan as 9x13, 8 in square or 23 cm round.')
    expect(text()).not.toContain('Scales the recipe')
  })

  it.each(['500 in', '0.5 in'])('refuses %s as past 100 times or a hundredth', async (typed) => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', typed)

    expect(text()).toContain('That is more than 100 times the recipe, or less than a hundredth of it.')
    expect((button('Scale') as HTMLButtonElement).disabled).toBe(true)
    expect(scale.value).toBe('1')
  })

  it('starts empty each time it opens, and Cancel leaves the scale alone', async () => {
    const scale = mountScale(cake)
    await openDialog()
    await type('your-pan', '9x13')
    button('Cancel').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(scale.value).toBe('1')

    await openDialog()
    expect(field('your-pan').value).toBe('')
  })
})
