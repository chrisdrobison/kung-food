import { describe, expect, it } from 'vitest'
import type { IngredientLineDetail } from '@/api'
import { makeFraction, makeLine, linkedSoup, soup } from '@/test/recipeFakes'
import { findFixtureRow } from '@/test/kitchenFixtures'
import type { UnitSystem } from '@/kitchen'
import { recipeFromApi } from './recipeFromApi'
import { type Ingredient, type Step, type UnitView, formatSpokenEstimate, formatFoodNote, formatIngredientAmount, formatIngredientLabel, describeShownIngredient, parseScale, splitStepIntoPieces } from './recipeModel'

const only = (over: Parameters<typeof makeLine>[1]) => recipeFromApi({
  ...soup,
  ingredientGroups: [{ id: 'g', name: null, lines: [makeLine('x', over)] }],
}).groups[0]!.ingredients[0]!

const formatAmount = (ingredient: Ingredient, scale = '1', view: UnitView = 'us') =>
  formatIngredientAmount(ingredient, parseScale(scale), view)

describe('mapping a recipe from the API', () => {
  const recipe = recipeFromApi(soup)

  it('keeps the groups, lines and steps in the order given', () => {
    expect(recipe.groups.map((g) => g.title)).toEqual(['Soup', 'Finish'])
    expect(recipe.groups[0]!.ingredients.map((i) => i.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(recipe.stepGroups.map((g) => g.steps.map((s) => s.text))).toEqual([
      ['Warm the oil.', 'Add the lentils.'],
      ['Serve hot.'],
    ])
    expect(recipe.stepGroups[1]!.title).toBeNull()
  })

  it('reads 1/3 as the exact fraction, not a float', () => {
    const flour = recipe.groups[0]!.ingredients[0]!
    expect(flour.quantity).toMatchObject({ kind: 'exact', lo: { n: 1n, d: 3n }, unit: { code: 'cup' } })
    expect(formatAmount(flour, '3')).toBe('1 cup')
  })

  it('reads a unitless quantity as a count and a quantityTo as a range', () => {
    const [, garlic, chilli] = recipe.groups[0]!.ingredients
    expect(garlic!.quantity).toMatchObject({ kind: 'exact', lo: { n: 4n, d: 1n }, unit: undefined })
    expect(chilli!.quantity).toMatchObject({ kind: 'range', lo: { n: 1n, d: 2n }, hi: { n: 1n, d: 1n }, unit: { code: 'tsp' } })
  })

  it('accepts fractions sent as strings', () => {
    const big = only({ quantity: { numerator: '9007199254740993', denominator: '3' }, food: 'rice', unit: 'g' })
    expect(big.quantity).toMatchObject({ lo: { n: 3002399751580331n, d: 1n } })
  })

  it('gives a line with no quantity no amount and its food and note as the label', () => {
    const salt = recipe.groups[0]!.ingredients[3]!
    expect(salt.quantity).toBeNull()
    expect(formatAmount(salt)).toBe('')
    expect(formatIngredientLabel(salt)).toBe('salt, to taste')
  })

  it('shows the original text for a line with nothing structured', () => {
    const loose = recipe.groups[0]!.ingredients[4]!
    expect(formatAmount(loose)).toBe('')
    expect(formatIngredientLabel(loose)).toBe('a handful of parsley, torn')
  })

  it('shows the original text, with no amount, for a quantity without a food or with a unit we do not know', () => {
    const noFood = only({ text: '2 cups of something', quantity: makeFraction(2), unit: 'cup' })
    expect([formatAmount(noFood), formatIngredientLabel(noFood)]).toEqual(['', '2 cups of something'])
    const odd = only({ text: 'a dash', quantity: makeFraction(1), unit: 'dash', food: 'bitters' })
    expect(odd.quantity).toBeNull()
  })

  it('does not throw on a fraction it cannot read', () => {
    expect(only({ quantity: makeFraction(1, 0), food: 'x' }).quantity).toBeNull()
    expect(only({ quantity: makeFraction(2), quantityTo: makeFraction(1), unit: 'g', food: 'x' }).quantity).toBeNull()
  })
})

describe('the estimated weight of a line', () => {
  const makeWeight = (grams: Parameters<typeof makeFraction>[0], gramsTo: ReturnType<typeof makeFraction> | null = null) => ({
    grams: makeFraction(grams),
    gramsTo,
    source: 'usda',
    estimate: true,
    basis: { measure: 'cup', preparation: null, grams: makeFraction(125) },
  })
  const flour = { text: '2 cups flour', quantity: makeFraction(2), unit: 'cup', food: 'flour' }

  it('is kept as exact fractions, with the high end of a range', () => {
    const basis = { measure: 'cup', preparation: null, grams: { n: 125n, d: 1n } }
    expect(only({ ...flour, weight: makeWeight(250) }).weight).toEqual({ grams: { n: 250n, d: 1n }, source: 'usda', basis })
    expect(only({ ...flour, weight: makeWeight(125, makeFraction(375, 2)) }).weight).toEqual({ grams: { n: 125n, d: 1n }, gramsTo: { n: 375n, d: 2n }, source: 'usda', basis })
  })

  it('says whose weight it is and the portion it came from, for one of the measure', () => {
    const household = { grams: makeFraction(240), gramsTo: null, source: 'household', estimate: false, basis: { measure: 'cup', preparation: 'sifted', grams: makeFraction(120) } }
    expect(only({ ...flour, weight: household }).weight).toEqual({
      grams: { n: 240n, d: 1n },
      source: 'household',
      basis: { measure: 'cup', preparation: 'sifted', grams: { n: 120n, d: 1n } },
    })
  })

  it('is USDA\'s, with no basis, for a recipe cached before household weights', () => {
    const cached = { grams: makeFraction(250), gramsTo: null, source: 'usda', estimate: true }
    expect(only({ ...flour, weight: cached as never }).weight).toEqual({ grams: { n: 250n, d: 1n }, source: 'usda' })
  })

  it('is absent when the API gave none, including for a recipe cached before weights existed', () => {
    expect(only(flour).weight).toBeUndefined()
    expect(only({ ...flour, weight: null }).weight).toBeUndefined()
  })

  it('is dropped with a quantity that could not be read, and when it cannot be read itself', () => {
    expect(only({ ...flour, unit: 'dash', weight: makeWeight(250) }).weight).toBeUndefined()
    expect(only({ ...flour, weight: makeWeight(250, makeFraction(1, 0)) }).weight).toBeUndefined()
  })

  it('makes the weight view show it, scaled exactly', () => {
    const ingredient = only({ ...flour, weight: makeWeight(250) })
    expect(describeShownIngredient(ingredient, parseScale('3/2'), 'weight')).toEqual({ text: '~380 g', estimate: true, weighed: true, tasteAdjust: false, notScaled: false })
    expect(describeShownIngredient(ingredient, parseScale('3/2'), 'metric')).toEqual({ text: '700 mL', estimate: false, weighed: false, tasteAdjust: false, notScaled: false })
    expect(describeShownIngredient(ingredient, parseScale('3/2'), 'us')).toEqual({ text: '3 cups', estimate: false, weighed: false, tasteAdjust: false, notScaled: false })
  })

  it('gives a line with no quantity no amount in the weight view', () => {
    expect(describeShownIngredient(only({ text: 'salt', food: 'salt' }), parseScale('1'), 'weight')).toEqual({ text: '', estimate: false, weighed: false, tasteAdjust: false, notScaled: false })
  })

  it('says an estimate in words', () => {
    expect(formatSpokenEstimate('~250 g')).toBe('about 250 g, estimated')
    expect(formatSpokenEstimate('~6 to 9 g')).toBe('about 6 to 9 g, estimated')
  })

  it('says ounces and pounds in words, one in the singular', () => {
    expect(formatSpokenEstimate('~9 oz')).toBe('about 9 ounces, estimated')
    expect(formatSpokenEstimate('~1 lb + 1 oz')).toBe('about 1 pound + 1 ounce, estimated')
    expect(formatSpokenEstimate('~14 oz to 1 lb + 5 oz')).toBe('about 14 ounces to 1 pound + 5 ounces, estimated')
    expect(formatSpokenEstimate('~1 to 2 lb')).toBe('about 1 to 2 pounds, estimated')
  })

  it('shows the weight view in ounces for the chosen unit', () => {
    const ingredient = only({ ...flour, weight: makeWeight(250) })
    expect(describeShownIngredient(ingredient, parseScale('3/2'), 'weight', 'oz')).toEqual({ text: '~13 oz', estimate: true, weighed: true, tasteAdjust: false, notScaled: false })
    expect(describeShownIngredient(ingredient, parseScale('3/2'), 'weight', 'g')).toEqual({ text: '~380 g', estimate: true, weighed: true, tasteAdjust: false, notScaled: false })
  })
})

describe('the amounts shown', () => {
  const ingredients = recipeFromApi(soup).groups.flatMap((g) => g.ingredients)

  it.each<[string, UnitSystem]>([
    ['1', 'us'],
    ['2', 'us'],
    ['1/2', 'us'],
  ])('at scale %s in the %s view, every quantity a golden fixture row covers shows that row\'s text', (scale, view) => {
    let pinned = 0
    for (const ingredient of ingredients) {
      if (!ingredient.quantity) continue
      const row = findFixtureRow(ingredient.quantity, undefined, parseScale(scale), view)
      if (!row) continue
      pinned++
      expect(formatAmount(ingredient, scale, view), ingredient.id).toBe(row.expect.text)
    }
    expect(pinned).toBeGreaterThanOrEqual(1)
  })

  it('shows 1/3 cup as a fraction and a range as a range', () => {
    expect(formatAmount(ingredients[0]!)).toBe('⅓ cup')
    expect(formatAmount(ingredients[2]!)).toBe('½ to 1 tsp')
  })
})

describe('the links of a step', () => {
  it('keeps each link with the line it points at', () => {
    const steps = recipeFromApi(linkedSoup).stepGroups[0]!.steps
    expect(steps[0]!.links).toEqual([{ lineIds: ['oil'], start: 9, length: 3 }])
    expect(steps[1]!.links.map((l) => l.lineIds)).toEqual([['chilli'], ['flour']])
  })

  it('reads positions the API sent as strings', () => {
    const detail = { ...soup, stepGroups: [{ id: 's', name: null, steps: [{ id: 'a', text: 'Warm the oil.', links: [{ lineId: 'oil', start: '9', length: '3' }] }] }] }
    expect(recipeFromApi(detail as unknown as typeof soup).stepGroups[0]!.steps[0]!.links).toEqual([{ lineIds: ['oil'], start: 9, length: 3 }])
  })

  it('reads a recipe cached before links existed, with only the links the app finds', () => {
    const cached = JSON.parse(JSON.stringify(soup)) as typeof soup
    for (const group of cached.stepGroups) for (const step of group.steps) delete (step as { links?: unknown }).links
    expect(recipeFromApi(cached).stepGroups[0]!.steps.map((s) => s.links)).toEqual([[{ lineIds: ['oil'], start: 9, length: 3, found: true }], []])
  })
})

describe('cutting a step into pieces', () => {
  const makeStep = (text: string, links: Step['links']): Step => ({ id: 's', text, links })

  it('gives plain and linked pieces in order that add up to the text', () => {
    const pieces = splitStepIntoPieces(makeStep('Add chilli and flour.', [{ lineIds: ['c'], start: 4, length: 6 }, { lineIds: ['f'], start: 15, length: 5 }]))
    expect(pieces).toEqual([
      { text: 'Add ' },
      { text: 'chilli', lineIds: ['c'] },
      { text: ' and ' },
      { text: 'flour', lineIds: ['f'] },
      { text: '.' },
    ])
    expect(pieces.map((p) => p.text).join('')).toBe('Add chilli and flour.')
  })

  it('is one plain piece with no links and none for no text', () => {
    expect(splitStepIntoPieces(makeStep('Serve.', []))).toEqual([{ text: 'Serve.' }])
    expect(splitStepIntoPieces(makeStep('', []))).toEqual([])
  })

  it('ignores a link that does not fit the text or overlaps one before it', () => {
    const pieces = splitStepIntoPieces(makeStep('Mix well', [{ lineIds: ['a'], start: 0, length: 3 }, { lineIds: ['b'], start: 2, length: 3 }, { lineIds: ['c'], start: 6, length: 9 }, { lineIds: ['d'], start: 3, length: 0 }]))
    expect(pieces.map((p) => p.text).join('')).toBe('Mix well')
    expect(pieces.filter((p) => p.lineIds).map((p) => p.lineIds)).toEqual([['a']])
  })
})

describe('where a recipe came from', () => {
  const provenance = { importId: 'i1', importedAt: '2026-12-09T00:00:00Z', parserVersion: 1, method: 'PastedText' as const }

  it('says pasted text, with no link, for a recipe saved from pasted text', () => {
    const recipe = recipeFromApi({ ...soup, provenance: { ...provenance, sourceUrl: null, kind: 'Text' } })

    expect(recipe.source).toEqual({ kind: 'pasted' })
    expect(recipe.imported?.pasted).toBe(true)
  })

  it('names the file, with no link, for a recipe saved from a file, and copes with a cached recipe that has no name', () => {
    const file = { ...provenance, method: 'DocumentText' as const, sourceUrl: null, kind: 'File' as const }

    const recipe = recipeFromApi({ ...soup, provenance: { ...file, fileName: 'stew.pdf' } })
    expect(recipe.source).toEqual({ kind: 'file', fileName: 'stew.pdf' })
    expect(recipe.imported?.file).toBe(true)
    expect(recipeFromApi({ ...soup, provenance: file }).source).toEqual({ kind: 'file', fileName: '' })
  })

  it('links the page for a recipe saved from a web address, and has no kind on an older cached recipe', () => {
    const page = { ...provenance, method: 'JsonLd' as const, sourceUrl: 'https://recipes.example/stew' }

    expect(recipeFromApi({ ...soup, provenance: page }).source).toEqual({ kind: 'page', url: 'https://recipes.example/stew', host: 'recipes.example' })
    expect(recipeFromApi({ ...soup, provenance: page }).imported?.pasted).toBeUndefined()
  })
})

describe('a recipe an assistant saved', () => {
  const assistant = { importId: null, importedAt: '2026-12-09T00:00:00Z', parserVersion: 2, method: 'AssistantSaved' as const, kind: 'Assistant' as const }

  it('names the token and has no import, so deleting it is not asked as for an imported recipe', () => {
    const recipe = recipeFromApi({ ...soup, provenance: { ...assistant, sourceUrl: null, assistantTokenName: 'Laptop' } })

    expect(recipe.source).toEqual({ kind: 'assistant', tokenName: 'Laptop' })
    expect(recipe.imported).toBeNull()
  })

  it('keeps the address only when it is a web address', () => {
    const linked = recipeFromApi({ ...soup, provenance: { ...assistant, sourceUrl: 'https://recipes.example/stew', assistantTokenName: 'Laptop' } })
    const hostile = recipeFromApi({ ...soup, provenance: { ...assistant, sourceUrl: 'javascript:alert(1)', assistantTokenName: 'Laptop' } })

    expect(linked.source).toEqual({ kind: 'assistant', tokenName: 'Laptop', link: { url: 'https://recipes.example/stew', host: 'recipes.example' } })
    expect(hostile.source).toEqual({ kind: 'assistant', tokenName: 'Laptop' })
  })
})

describe('a line the catalogue knows', () => {
  it('keeps the food it was matched to and reads a line with none as having none', () => {
    const known = only({ knownFood: { id: 'green-onion', name: 'Green onion', category: 'Vegetable', aisle: 'Produce', scaleMode: 'sublinear' } })

    expect(known.knownFood).toEqual({ id: 'green-onion', name: 'Green onion', aisle: 'Produce', scaleMode: 'sublinear' })
    expect(formatFoodNote(known.knownFood!)).toBe('Green onion, produce')
    expect(formatFoodNote({ name: 'Butter', aisle: 'DairyAndEggs' })).toBe('Butter, dairy and eggs')
    expect(only({}).knownFood).toBeNull()
  })

  it('reads a food kept before scale modes as linear', () => {
    const old = { id: 'salt', name: 'Salt', category: 'Spice', aisle: 'SpicesAndSeasonings' } as IngredientLineDetail['knownFood']

    expect(only({ knownFood: old }).knownFood!.scaleMode).toBe('linear')
  })
})
