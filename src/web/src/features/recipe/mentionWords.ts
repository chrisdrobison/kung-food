// The English words ingredientMentions.ts matches by. Each list is read in the singular.

const listWords = (words: string) => words.trim().split(/\s+/)

export const unitAndContainerWords = listWords(`
  cup tbsp tbs tablespoon tsp teaspoon oz ounce lb pound g kg ml l gram kilogram litre liter millilitre milliliter pint quart gallon
  inch cm can jar packet package pkg bag box bottle tin carton container pinch dash handful bunch
`)

export const preparationWords = listWords(`
  fresh freshly large small medium chopped minced diced sliced cubed julienned thinly finely roughly coarsely grated shredded crumbled
  peeled softened melted boneless skinless toasted roasted cooked uncooked dry dried reduced optional packed ripe good quality extra
  virgin lightly drained rinsed crushed smashed halved quartered trimmed stemmed scrubbed beaten sifted separated pitted seeded cored
  deveined thawed frozen chilled cooled warmed warm cold lukewarm boiling zested juiced squeezed shaved torn mashed divided cut added
  more needed desired choice soft taste room temperature a an the some few couple one two three full your
`)

/** A segment of a line stops at one of these. */
export const cutWords = listWords('for about in with to from if until such like optional at as into on')

export const separatorWords = listWords('or and plus')

/** A name is still the food when the step leaves these off its start. */
export const varietyWords = listWords(`
  red green white black yellow brown purple dark light golden ground kosher sea flaky table unsalted salted granulated caster whole
  heavy all purpose plain baby sweet neutral vegetable
`)

/** Variety words that say only the grade: the step's "brown sugar" is as much light brown sugar as brown sugar. */
export const gradeWords = listWords('light dark ground kosher sea flaky table unsalted salted granulated caster whole heavy all purpose plain baby neutral')

/** Words that say too little to stand for a food when they are only the end of its name. */
export const genericWords = listWords(`
  sauce powder paste seasoning mix mixture juice zest seed leaf extract crisp flake salad syrup starch soda crumb topping dressing chip
  candy spice dough filling water half piece slice wedge stick head ear stalk sprig strip cube roast packet
  chop roll wrap sprinkle fry mince peel puree rub
`)

/** A last word that names a part or a cut, so "chicken thighs" is also "chicken". */
export const portionWords = listWords(`
  thigh breast wing drumstick leg fillet filet loin chop chops shoulder belly tenderloin chuck brisket rib rump sirloin shank steak clove leaf sprig stalk stick floret wedge slice cube piece strip kernel root
  bulb head ear half meat candy reggiano pepper peppers
`)

/** Words that never stand for a food once its last word is left off: "back" is not baby back ribs. */
export const cutNameWords = listWords('back top short hot mini round cube sharp prime')

/** Last words that can be left off, each after these only: "vanilla extract" is also "vanilla", but taco sauce is not the tacos. */
export const kindWords: Record<string, string[]> = {
  sauce: listWords('hoisin worcestershire soy sriracha harissa'),
  extract: listWords('vanilla'),
  paste: listWords('miso harissa vanilla'),
  syrup: listWords('maple'),
  juice: listWords('lemon lime orange'),
  powder: listWords('cocoa'),
  chip: listWords('chocolate'),
  seed: listWords('cumin'),
}

/** Cheeses a step can call "cheese" though their line does not say so. */
export const cheeseWords = listWords(`
  cheddar mozzarella parmesan parmigiano pecorino gruyere feta ricotta gouda provolone brie halloumi cotija fontina asiago jack colby
  queso burrata paneer manchego
`)

/** "Cheddar cheese" is also "cheddar", but not after one of these. */
export const wordsThatNeedCheese = listWords('cream goat blue cottage string')

/** Foods that are not a kind of their last word: the step's "cheese" is never cream cheese. */
export const wholeNames = ['cream cheese', 'cottage cheese', 'sour cream', 'ice cream', 'peanut butter', 'almond butter', 'cashew butter', 'apple butter', 'cocoa butter']

/** The peppers that are ground; every other pepper is the vegetable, which a step can call "peppers". */
export const spicePepperWords = listWords('black white pink cayenne ground cracked lemon szechuan sichuan')

/** Of those, the ones a step means by "pepper" alone. */
export const tablePepperWords = listWords('black white pink ground cracked')

/** Before "pepper" in a step, these make it another pepper than the ground one. */
export const otherPepperWords = listWords('bell red green yellow orange cayenne jalapeno serrano chili chile')

/** Said before "the", these are what to do and not a food: "cream the butter". */
export const verbWords = listWords('cream squash')

/** Water a pot is filled with is not the water on the list. */
export const vesselWords = listWords('pot pan saucepan stockpot kettle')

/** Plurals that stay as they are, for in the singular they are another food or what to do: "peppers", "chop the onion". */
export const keptPlurals = ['peppers', 'chops', 'rolls', 'wraps', 'sprinkles', 'fries']

/** A mention followed by one of these is another food: "garlic powder" is not garlic. */
export const otherFoodWords = listWords('powder stock broth vinegar oil sauce paste milk butter bread syrup cooker seasoning salt pot')

export const dairyWords = listWords('butter milk cream')

/** "peanut butter" and "sour cream" are not butter or cream. */
export const dairyQualifiers = listWords('peanut almond cashew apple coconut oat soy sour ice')
