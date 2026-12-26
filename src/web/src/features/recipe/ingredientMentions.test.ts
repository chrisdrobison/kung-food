import { describe, expect, it } from 'vitest'
import { findIngredientMentions } from './ingredientMentions'
import type { Ingredient, IngredientGroup, StepLink } from './recipeModel'

const makeLine = (id: string, food: string | null, over: Partial<Ingredient> = {}): Ingredient => ({ id, text: food ?? '', food, note: null, quantity: null, ...over })
/** Lines whose id is their food. */
const makeGroup = (title: string | null, ...foods: (string | Ingredient)[]): IngredientGroup => ({
  id: title ?? 'main',
  title,
  ingredients: foods.map((food) => (typeof food === 'string' ? makeLine(food, food) : food)),
})

function findLinks(groups: IngredientGroup[], text: string, links: StepLink[] = [], title: string | null = null) {
  const found = findIngredientMentions(groups, [{ id: 's', title, steps: [{ id: 'a', text, links }] }])
  return found[0]!.steps[0]!.links
}

/** Each mention as its words and line ids. */
const listMentions = (groups: IngredientGroup[], text: string, links: StepLink[] = [], title: string | null = null) =>
  findLinks(groups, text, links, title).map((link) => [text.slice(link.start, link.start + link.length), ...link.lineIds])

const findIn = (foods: (string | Ingredient)[], text: string) => listMentions([makeGroup(null, ...foods)], text)

describe('findIngredientMentions', () => {
  it.each([
    ['the whole name', ['olive oil'], 'Warm the olive oil.', [['olive oil', 'olive oil']]],
    ['a shorter ending', ['olive oil'], 'Warm the oil.', [['oil', 'olive oil']]],
    ['every mention', ['garlic'], 'Fry the garlic, then add more Garlic.', [['garlic', 'garlic'], ['Garlic', 'garlic']]],
    ['a portion word left out', ['boneless chicken thighs', 'garlic cloves'], 'Brown the chicken with the garlic.', [['chicken', 'boneless chicken thighs'], ['garlic', 'garlic cloves']]],
    ['a sauce, extract or cheese left out', ['vanilla extract', 'hoisin sauce', 'gruyere cheese', 'lime juice'], 'Mix vanilla, hoisin, gruyere and lime.', [['vanilla', 'vanilla extract'], ['hoisin', 'hoisin sauce'], ['gruyere', 'gruyere cheese'], ['lime', 'lime juice']]],
    ['never the food a stock, vinegar or milk is made of', ['chicken stock', 'rice vinegar', 'oat milk'], 'Add the chicken, rice and oat.', []],
    ['not a remainder that only says what kind', ['baking powder', 'hot sauce', 'cream cheese'], 'Stop baking while hot, then whip the cream.', []],
    ['a variety word left out', ['all-purpose flour', 'ground beef', 'green onions'], 'Toss the beef in flour and top with onion.', [['beef', 'ground beef'], ['flour', 'all-purpose flour'], ['onion', 'green onions']]],
    ['never a variety word alone', ['egg whites', 'green beans'], 'Cook until white and green.', []],
    ['never a generic word alone', ['soy sauce', 'sesame seeds', 'half and half'], 'Cut in half, pour the sauce and scrape out the seeds.', []],
    ['a generic word that is the whole name', ['water'], 'Boil the water.', [['water', 'water']]],
    ['singular and plural', ['olives', 'chives', 'cloves', 'bay leaves', 'tomatoes', 'peaches', 'cherries', 'asparagus'], 'Add an olive, a chive, a clove, a bay leaf, a tomato, a peach, a cherry and the asparagus.', [['olive', 'olives'], ['chive', 'chives'], ['clove', 'cloves'], ['bay leaf', 'bay leaves'], ['tomato', 'tomatoes'], ['peach', 'peaches'], ['cherry', 'cherries'], ['asparagus', 'asparagus']]],
    ['accents and apostrophes', ['jalapeño', "za'atar"], 'Scatter the jalapeno and za’atar.', [['jalapeno', 'jalapeño'], ['za’atar', "za'atar"]]],
    ['a hyphen between words', ['half and half'], 'Pour in the half-and-half.', [['half-and-half', 'half and half']]],
    ['no punctuation between words', ['olive oil'], 'Stone each olive, oil the pan.', [['oil', 'olive oil']]],
    ['units and preparation words', ['large eggs, beaten', 'can chopped tomatoes'], 'Stir the eggs into the tomatoes.', [['eggs', 'large eggs, beaten'], ['tomatoes', 'can chopped tomatoes']]],
    ['nothing after for, to or with', ['butter for the pan', 'salt to taste', 'bone-in pork chops'], 'Heat the pan and taste the pork.', [['pork', 'bone-in pork chops']]],
    ['two foods on one line', ['Salt and ground white pepper'], 'Add salt and pepper.', [['salt', 'Salt and ground white pepper'], ['pepper', 'Salt and ground white pepper']]],
    ['an amount inside a line', ['clove 4 cups whole milk'], 'Drop a clove into the milk.', [['clove', 'clove 4 cups whole milk'], ['milk', 'clove 4 cups whole milk']]],
    ['several foods after a label', ['Sauce: 1/3 cup honey, 1/4 cup soy sauce'], 'Whisk the honey into the sauce with soy sauce.', [['honey', 'Sauce: 1/3 cup honey, 1/4 cup soy sauce'], ['soy sauce', 'Sauce: 1/3 cup honey, 1/4 cup soy sauce']]],
    ['X of Y', ['juice of 1 orange', 'cloves of garlic', 'pinch of nutmeg'], 'Add orange juice, then the garlic cloves and nutmeg.', [['orange juice', 'juice of 1 orange'], ['garlic cloves', 'cloves of garlic'], ['nutmeg', 'pinch of nutmeg']]],
    ['not the first word of X of Y alone', ['cream of tartar', 'cloves of garlic'], 'Whip the cream with a clove.', []],
    ['X of Y said as written', ['cream of tartar'], 'Add the cream of tartar.', [['cream of tartar', 'cream of tartar']]],
    ['the longer name of two', ['garlic', 'garlic powder'], 'Add the garlic powder.', [['garlic powder', 'garlic powder']]],
    ['not another food named after this one', ['garlic', 'chicken', 'rice', 'sesame'], 'Add garlic powder, chicken-stock, rice vinegar and sesame oil.', []],
    ['not peanut butter, coconut milk or sour cream', ['butter', 'milk', 'heavy cream'], 'Add peanut butter, coconut milk and sour cream.', []],
    ['peanut butter that is listed', ['peanut butter', 'butter'], 'Add peanut butter.', [['peanut butter', 'peanut butter']]],
    ['both lines when only the grade differs', ['light brown sugar', 'brown sugar for coating'], 'Beat in the brown sugar.', [['brown sugar', 'light brown sugar', 'brown sugar for coating']]],
    ['the plain food before another kind of it', ['green onions', 'onion'], 'Soften the onion.', [['onion', 'onion']]],
    ['a cheese by its first name, and a food "of choice"', ['Parmigiano Reggiano', 'salsa of choice', 'soft caramel candies'], 'Add Parmigiano, salsa and a caramel.', [['Parmigiano', 'Parmigiano Reggiano'], ['salsa', 'salsa of choice'], ['caramel', 'soft caramel candies']]],
    ['a food written as a label', ['Butter: 2 tbsp'], 'Melt the butter.', [['butter', 'Butter: 2 tbsp']]],
    ['the vegetable for peppers, and the spice for pepper', ['red bell pepper', 'black pepper', 'red pepper flakes'], 'Fry the peppers, slice the red pepper and season with pepper.', [['peppers', 'red bell pepper'], ['red pepper', 'red bell pepper'], ['pepper', 'black pepper']]],
    ['no spice for peppers that are not listed', ['ground black pepper'], 'Seed the peppers.', []],
    ['both lines when each is a kind of the food', ['brown sugar', 'powdered sugar'], 'Beat in the sugar.', [['sugar', 'brown sugar', 'powdered sugar']]],
    ['not the dish named like its sauce, powder or noodles', ['chili powder', 'taco sauce', 'lasagna noodles', 'onion powder', 'pancake syrup', 'chocolate syrup'], 'Serve the chili, tacos, lasagna, onion, pancakes and chocolate.', []],
    ['cheese that is not cream cheese', ['cream cheese', 'shredded cheddar cheese'], 'Sprinkle with the cheese.', [['cheese', 'shredded cheddar cheese']]],
    ['no cream cheese for cheese, nor sour cream for cream', ['cream cheese', 'sour cream', 'peanut butter'], 'Add the cheese, cream and butter.', []],
    ['not cream and squash when they say what to do', ['heavy cream', 'butternut squash', 'butter'], 'Cream the butter, squash the lumps, then add the cream.', [['butter', 'butter'], ['cream', 'heavy cream']]],
    ['not the water a pot is filled with', ['water'], 'Boil a pot of water, or salted water, then add the water.', [['water', 'water']]],
    ['no chops, rolls or peel in what to do', ['pork chops', 'slider rolls', 'rainbow sprinkles', 'french fries', 'orange peel', 'lamb mince'], 'Chop, roll, sprinkle, fry, peel and mince the rest.', []],
    ['chops, rolls and sprinkles as foods', ['pork chops', 'slider rolls', 'rainbow sprinkles'], 'Rest the chops, split the rolls and add sprinkles.', [['chops', 'pork chops'], ['rolls', 'slider rolls'], ['sprinkles', 'rainbow sprinkles']]],
    ['no vegetable for salt and pepper', ['green bell pepper', 'salt'], 'Season with salt and pepper, then add the pepper.', [['salt', 'salt'], ['pepper', 'green bell pepper']]],
    ['cayenne no sooner than the vegetable for pepper', ['green bell pepper', 'cayenne pepper'], 'Soften the pepper.', [['pepper', 'green bell pepper', 'cayenne pepper']]],
    ['no cut or kind by a word that is not its food', ['baby back ribs', 'top sirloin', 'short ribs', 'strip steaks', 'hot peppers'], 'Put back in the oven, slice into strips, stop short of done, top and serve hot.', []],
    ['no black pepper for another pepper', ['black pepper', 'chili flakes'], 'Add bell pepper, jalapeño pepper and red pepper flakes, then pepper.', [['pepper', 'black pepper']]],
    ['no vegetable for ground pepper', ['green bell pepper'], 'Season with salt and black pepper, or freshly ground pepper.', []],
    ['every cheese for cheese', ['ricotta cheese', 'shredded mozzarella', 'cream cheese'], 'Finish with cheese.', [['cheese', 'ricotta cheese', 'shredded mozzarella']]],
    ['a meat without its cut, cocoa and chocolate', ['pork shoulder', 'beef brisket', 'cocoa powder', 'dark chocolate chips'], 'Brown the pork and beef; melt the chocolate with cocoa.', [['pork', 'pork shoulder'], ['beef', 'beef brisket'], ['chocolate', 'dark chocolate chips'], ['cocoa', 'cocoa powder']]],
    ['crushed red pepper as the flakes', ['red bell pepper', 'red pepper flakes'], 'Add crushed red pepper.', [['crushed red pepper', 'red pepper flakes']]],
    ['no stock for a stock pot', ['chicken stock'], 'Fill a large stock pot, then add the stock.', [['stock', 'chicken stock']]],
    ['a colour alone never', ['green peppers', 'golden syrup'], 'Fry until green, then add the syrup.', [['syrup', 'golden syrup']]],
    ['a low-fat food', ['low-fat yogurt'], 'Stir in the yogurt; cream together the rest.', [['yogurt', 'low-fat yogurt']]],
    ['the word after a rejected one', ['butter', 'salt'], 'Make garlic butter salt.', [['salt', 'salt']]],
  ] as [string, string[], string, string[][]][])('finds %s', (_rule, foods, step, expected) => {
    expect(findIn(foods, step)).toEqual(expected)
  })

  it('takes the text of a line with no food, and the name of its known food', () => {
    const loose = makeLine('a', null, { text: 'a handful of parsley, torn' })
    const known = makeLine('b', 'EVOO', { knownFood: { id: 'f', name: 'olive oil', aisle: 'Oils' } })

    expect(findIn([loose, known], 'Toss the parsley in olive oil.')).toEqual([['parsley', 'a'], ['olive oil', 'b']])
  })

  const butters = [makeGroup('Sauce', makeLine('s', 'butter')), makeGroup('Rice', makeLine('r', 'butter'))]

  it.each([
    ['Sauce', [['butter', 's']]],
    [' For the rice: ', [['butter', 'r']]],
    ['To make the sauce', [['butter', 's']]],
    ['Topping', [['butter', 's', 'r']]],
    [null, [['butter', 's', 'r']]],
  ])('takes the line of the group named like the step group %s, else every line that ties', (title, expected) => {
    expect(listMentions(butters, 'Melt the butter.', [], title)).toEqual(expected)
  })

  it('takes the line of the step group though another group has a closer name, but not one that is only part of a name', () => {
    const groups = [makeGroup('Sauce', 'ground white pepper'), makeGroup('Salad', 'red bell pepper'), makeGroup('Chicken', 'pepper')]

    expect(listMentions(groups, 'Add pepper.', [], 'Sauce')).toEqual([['pepper', 'ground white pepper']])
    expect(listMentions(groups, 'Add pepper.', [], 'Salad')).toEqual([['pepper', 'ground white pepper', 'pepper']])
  })

  it('takes a kind of the food in the step group over the plain food of another', () => {
    const groups = [makeGroup('Filling', 'sugar'), makeGroup('Topping', 'brown sugar')]

    expect(listMentions(groups, 'Mix in the sugar.', [], 'Topping')).toEqual([['sugar', 'brown sugar']])
  })

  it('takes the line of the step group when the step leaves out the cut in both groups', () => {
    const groups = [makeGroup('Soup', 'chicken legs'), makeGroup('Pie', 'chicken thighs')]

    expect(listMentions(groups, 'Add the chicken.', [], 'Pie')).toEqual([['chicken', 'chicken thighs']])
  })

  it('keeps a link made by hand as it is, never overlaps it, and finds the rest', () => {
    const hand: StepLink = { lineIds: ['chicken'], start: 8, length: 5 }
    const groups = [makeGroup(null, 'olive oil', 'chicken', 'garlic')]

    expect(findLinks(groups, 'Add the olive oil and garlic.', [hand])).toEqual([
      { lineIds: ['chicken'], start: 8, length: 5 },
      { lineIds: ['olive oil'], start: 14, length: 3, found: true },
      { lineIds: ['garlic'], start: 22, length: 6, found: true },
    ])
  })

  it('finds the words under a link made by hand that does not fit the text', () => {
    const hand: StepLink = { lineIds: ['butter'], start: 8, length: 900 }

    expect(listMentions([makeGroup(null, 'garlic', 'butter')], 'Add the garlic.', [hand])).toContainEqual(['garlic', 'garlic'])
  })

  it('reads a very long step with no punctuation quickly', () => {
    const groups = [makeGroup(null, ...Array.from({ length: 200 }, (_, at) => `olive oil number${at}x`))]
    const began = performance.now()
    findLinks(groups, 'stir and wait '.repeat(350))

    expect(performance.now() - began).toBeLessThan(500)
  })

  it('counts where a mention is in the text as written, past accents and emoji', () => {
    const text = '🔥 Sauté the jalapeño.'

    expect(findLinks([makeGroup(null, 'jalapeno')], text)).toEqual([{ lineIds: ['jalapeno'], start: text.indexOf('jalapeño'), length: 8, found: true }])
  })
})
