import { describe, expect, it } from 'vitest'
import type { RecipeChangeDetail } from '@/api'
import { makeFraction, makeLine } from '@/test/recipeFakes'
import { describeChange, describeChanges } from './changeSentences'

const makeChange = (over: Partial<RecipeChangeDetail> & Pick<RecipeChangeDetail, 'kind'>): RecipeChangeDetail => ({
  title: null,
  previousTitle: null,
  groupId: null,
  groupName: null,
  previousGroupName: null,
  line: null,
  previousLine: null,
  step: null,
  previousStep: null,
  part: null,
  ...over,
})

const flour = (over = {}) => makeLine('flour', { text: '2 cups flour', quantity: makeFraction(2), unit: 'cup', food: 'flour', ...over })
const salt = makeLine('salt', { text: '1 tsp salt', quantity: makeFraction(1), unit: 'tsp', food: 'salt' })

describe('describing a change in recipe terms', () => {
  it('says an amount changed with the old and the new amount', () => {
    const sentence = describeChange(
      makeChange({ kind: 'IngredientAmountChanged', previousLine: flour(), line: flour({ quantity: makeFraction(5, 2) }) }),
    )
    expect(sentence).toBe('Flour: 2 cups → 2½ cups')
  })

  it('keeps an exact third and a range exact', () => {
    expect(
      describeChange(
        makeChange({
          kind: 'IngredientAmountChanged',
          previousLine: flour({ quantity: makeFraction(1, 3) }),
          line: flour({ quantity: makeFraction(1, 2), quantityTo: makeFraction(2, 3) }),
        }),
      ),
    ).toBe('Flour: ⅓ cup → ½ to ⅔ cup')
  })

  it('reads a unit change with the same number as an amount change', () => {
    expect(
      describeChange(makeChange({ kind: 'IngredientAmountChanged', previousLine: flour(), line: flour({ unit: 'tbsp' }) })),
    ).toBe('Flour: 2 cups → 2 tbsp')
  })

  it('says so when an amount was added or taken away', () => {
    const none = flour({ quantity: null, unit: null })
    expect(describeChange(makeChange({ kind: 'IngredientAmountChanged', previousLine: none, line: flour() }))).toBe(
      'Flour: no amount → 2 cups',
    )
    expect(describeChange(makeChange({ kind: 'IngredientAmountChanged', previousLine: flour(), line: none }))).toBe(
      'Flour: 2 cups → no amount',
    )
  })

  it('shows the exact fractions when the rounded amounts would read the same', () => {
    const sentence = describeChange(
      makeChange({ kind: 'IngredientAmountChanged', previousLine: flour({ quantity: makeFraction(200) }), line: flour({ quantity: makeFraction(2001, 10) }) }),
    )
    expect(sentence).toBe('Flour: 200 cup → 200 1/10 cup')
  })

  it('shows metric amounts when the recipe is viewed in metric', () => {
    const sentence = describeChange(
      makeChange({ kind: 'IngredientAmountChanged', previousLine: flour(), line: flour({ quantity: makeFraction(3) }) }),
      'metric',
    )
    expect(sentence).toMatch(/^Flour: \d+ mL → \d+ mL$/)
  })

  it('tells an added line with its group, and without one', () => {
    expect(describeChange(makeChange({ kind: 'IngredientLineAdded', line: salt, groupName: 'For the sauce' }))).toBe(
      'Added 1 tsp salt to For the sauce',
    )
    expect(describeChange(makeChange({ kind: 'IngredientLineAdded', line: salt }))).toBe('Added 1 tsp salt')
  })

  it('tells a removed line, using its text when it has no food', () => {
    expect(describeChange(makeChange({ kind: 'IngredientLineRemoved', line: salt, groupName: 'Topping' }))).toBe(
      'Removed 1 tsp salt from Topping',
    )
    expect(describeChange(makeChange({ kind: 'IngredientLineRemoved', line: makeLine('x', { text: 'a handful of parsley' }) }))).toBe(
      'Removed a handful of parsley',
    )
  })

  it('tells a moved line from one group to another', () => {
    expect(
      describeChange(makeChange({ kind: 'IngredientLineMoved', line: salt, previousGroupName: 'Batter', groupName: 'Topping' })),
    ).toBe('Moved salt from Batter to Topping')
    expect(describeChange(makeChange({ kind: 'IngredientLineMoved', line: salt, previousGroupName: null, groupName: 'Topping' }))).toBe(
      'Moved salt from the unnamed group to Topping',
    )
  })

  it('tells food, note and text changes', () => {
    expect(describeChange(makeChange({ kind: 'IngredientFoodChanged', previousLine: flour(), line: flour({ food: 'plain flour' }) }))).toBe(
      'Food changed from “flour” to “plain flour”',
    )
    expect(
      describeChange(makeChange({ kind: 'IngredientNoteChanged', previousLine: flour({ note: null }), line: flour({ note: 'sifted' }) })),
    ).toBe('Flour: note nothing → “sifted”')
    expect(
      describeChange(makeChange({ kind: 'IngredientTextChanged', previousLine: flour(), line: flour({ text: '2 c flour' }) })),
    ).toBe('Flour: text “2 cups flour” → “2 c flour”')
  })

  it('tells title and group changes', () => {
    expect(describeChange(makeChange({ kind: 'TitleChanged', previousTitle: 'Soup', title: 'Lentil soup' }))).toBe(
      'Title changed from “Soup” to “Lentil soup”',
    )
    expect(describeChange(makeChange({ kind: 'IngredientGroupAdded', groupName: 'Sauce' }))).toBe('Added the ingredient group “Sauce”')
    expect(describeChange(makeChange({ kind: 'IngredientGroupRemoved', groupName: 'Sauce' }))).toBe('Removed the ingredient group “Sauce”')
    expect(describeChange(makeChange({ kind: 'IngredientGroupRenamed', previousGroupName: 'Batter', groupName: 'Wet and dry' }))).toBe(
      'Renamed the ingredient group “Batter” to “Wet and dry”',
    )
    expect(describeChange(makeChange({ kind: 'StepGroupAdded', groupName: 'Cook' }))).toBe('Added the step group “Cook”')
    expect(describeChange(makeChange({ kind: 'StepGroupRemoved', groupName: 'Cook' }))).toBe('Removed the step group “Cook”')
    expect(describeChange(makeChange({ kind: 'StepGroupRenamed', previousGroupName: 'Cook', groupName: 'Fry' }))).toBe(
      'Renamed the step group “Cook” to “Fry”',
    )
  })

  it('tells step changes', () => {
    const whisk = { id: 'a', text: 'Whisk.', links: [] }
    expect(describeChange(makeChange({ kind: 'StepAdded', step: whisk, groupName: 'Mix' }))).toBe('Added the step “Whisk.” to Mix')
    expect(describeChange(makeChange({ kind: 'StepRemoved', step: whisk }))).toBe('Removed the step “Whisk.”')
    expect(describeChange(makeChange({ kind: 'StepMoved', step: whisk, previousGroupName: 'Mix', groupName: 'Cook' }))).toBe(
      'Moved the step “Whisk.” from Mix to Cook',
    )
    expect(describeChange(makeChange({ kind: 'StepTextChanged', previousStep: whisk, step: { id: 'a', text: 'Whisk well.', links: [] } }))).toBe(
      'Step changed: “Whisk.” → “Whisk well.”',
    )
  })

  it('tells that the ingredients a step links changed', () => {
    const step = { id: 'a', text: 'Whisk the eggs.', links: [{ lineId: 'e', start: 10, length: 4 }] }
    expect(describeChange(makeChange({ kind: 'StepLinksChanged', previousStep: { ...step, links: [] }, step }))).toBe(
      'Changed the linked ingredients in the step “Whisk the eggs.”',
    )
  })

  it('shortens a long step', () => {
    const long = { id: 'a', text: 'Stir '.repeat(40), links: [] }
    expect(describeChange(makeChange({ kind: 'StepRemoved', step: long }))).toMatch(/^Removed the step “Stir (Stir )*Stir…”$/)
  })

  it('tells each kind of reordering', () => {
    expect(describeChange(makeChange({ kind: 'PartsReordered', part: 'IngredientGroups' }))).toBe('Reordered the ingredient groups')
    expect(describeChange(makeChange({ kind: 'PartsReordered', part: 'IngredientLines', groupName: 'Batter' }))).toBe(
      'Reordered the ingredients in Batter',
    )
    expect(describeChange(makeChange({ kind: 'PartsReordered', part: 'StepGroups' }))).toBe('Reordered the step groups')
    expect(describeChange(makeChange({ kind: 'PartsReordered', part: 'Steps' }))).toBe('Reordered the steps')
  })
})

describe('describing a change of the recipe a line uses', () => {
  const dough = makeLine('dough', { text: '1 batch pizza dough', food: 'pizza dough' })
  const makeLinked = (title: string, id = 'r1') => ({ ...dough, subRecipe: { id, title } })

  it('says a line was linked to a recipe', () => {
    expect(describeChange(makeChange({ kind: 'IngredientSubRecipeChanged', previousLine: dough, line: makeLinked('') }))).toBe('Linked Pizza dough to a recipe')
  })

  it('says the recipe a line uses was changed', () => {
    expect(describeChange(makeChange({ kind: 'IngredientSubRecipeChanged', previousLine: makeLinked('', 'r1'), line: makeLinked('', 'r2') }))).toBe(
      'Changed the recipe Pizza dough links to',
    )
  })

  it('says the link was removed', () => {
    expect(describeChange(makeChange({ kind: 'IngredientSubRecipeChanged', previousLine: makeLinked(''), line: dough }))).toBe(
      'Removed the recipe link from Pizza dough',
    )
  })

  it('names a line with no food by its text', () => {
    const plain = makeLine('d', { text: '1 batch dough' })
    expect(describeChange(makeChange({ kind: 'IngredientSubRecipeChanged', previousLine: plain, line: { ...plain, subRecipe: { id: 'r1', title: '' } } }))).toBe(
      'Linked 1 batch dough to a recipe',
    )
  })
})

describe('describing a list of changes', () => {
  it('leaves out a text change that goes with a change to the amount of the same line', () => {
    const sentences = describeChanges([
      makeChange({ kind: 'IngredientAmountChanged', previousLine: flour(), line: flour({ quantity: makeFraction(5, 2), text: '2 1/2 cups flour' }) }),
      makeChange({ kind: 'IngredientTextChanged', previousLine: flour(), line: flour({ quantity: makeFraction(5, 2), text: '2 1/2 cups flour' }) }),
    ])
    expect(sentences).toEqual(['Flour: 2 cups → 2½ cups'])
  })

  it('keeps a text change that stands alone', () => {
    const sentences = describeChanges([makeChange({ kind: 'IngredientTextChanged', previousLine: flour(), line: flour({ text: '2 c flour' }) })])
    expect(sentences).toEqual(['Flour: text “2 cups flour” → “2 c flour”'])
  })
})

describe('describing yield, times and notes', () => {
  it('says a yield was added, changed and removed', () => {
    const six = { amount: makeFraction(6), amountTo: null, unit: 'servings' }
    const eight = { amount: makeFraction(8), amountTo: null, unit: 'servings' }
    expect(describeChange(makeChange({ kind: 'YieldChanged', yield: six }))).toBe('Yield added: 6 servings')
    expect(describeChange(makeChange({ kind: 'YieldChanged', previousYield: six, yield: eight }))).toBe('Yield changed from 6 servings to 8 servings')
    expect(describeChange(makeChange({ kind: 'YieldChanged', previousYield: six }))).toBe('Yield removed (was 6 servings)')
  })

  it('says a range and a yield in words', () => {
    const range = { amount: makeFraction(4), amountTo: makeFraction(6), unit: 'servings' }
    const words = { amount: null, amountTo: null, unit: 'one 9-inch pie' }
    expect(describeChange(makeChange({ kind: 'YieldChanged', previousYield: words, yield: range }))).toBe(
      'Yield changed from one 9-inch pie to 4 to 6 servings',
    )
  })

  it('says a time was added, changed and removed in hours and minutes', () => {
    expect(describeChange(makeChange({ kind: 'PrepTimeChanged', minutes: 45 }))).toBe('Prep time added: 45 min')
    expect(describeChange(makeChange({ kind: 'CookTimeChanged', previousMinutes: 45, minutes: 90 }))).toBe('Cook time changed from 45 min to 1 hr 30 min')
    expect(describeChange(makeChange({ kind: 'TotalTimeChanged', previousMinutes: 120 }))).toBe('Total time removed (was 2 hr)')
  })

  it('says a note was added, changed, removed and reordered', () => {
    expect(describeChange(makeChange({ kind: 'NoteAdded', note: 'Keeps two days.' }))).toBe('Note added: “Keeps two days.”')
    expect(describeChange(makeChange({ kind: 'NoteRemoved', note: 'Keeps two days.' }))).toBe('Note removed: “Keeps two days.”')
    expect(describeChange(makeChange({ kind: 'NoteChanged', previousNote: 'Keeps two days.', note: 'Keeps a week.' }))).toBe(
      'Note changed: “Keeps two days.” → “Keeps a week.”',
    )
    expect(describeChange(makeChange({ kind: 'PartsReordered', part: 'Notes' }))).toBe('Reordered the notes')
  })
})
