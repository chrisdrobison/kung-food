import type { CoverDrawing } from './coverDrawings'

/** A drawing made from a food; a plate or a pot stands for the rest and borrows one of their colours. */
export type CoverColour = Exclude<CoverDrawing, 'plate' | 'pot'>

export interface Cover {
  drawing: CoverDrawing
  colour: CoverColour
}

const words: Record<CoverColour, string> = {
  citrus: 'lemon lime orange grapefruit citrus clementine mandarin yuzu',
  mushroom: 'mushroom shiitake porcini portobello truffle chanterelle',
  fish: 'fish salmon tuna cod trout halibut haddock tilapia mackerel sardine anchovy shrimp prawn crab lobster scallop clam mussel squid calamari seafood sushi',
  bowl: 'soup stew chili chilli curry broth chowder bisque dal dhal daal minestrone gumbo gazpacho goulash tagine risotto porridge oatmeal oats congee pho',
  loaf: 'bread loaf roll bun toast sourdough focaccia baguette bagel biscuit scone sandwich naan brioche pretzel',
  cake: 'cake cupcake cheesecake brownie cookie muffin tart pie cobbler crumble pudding torte tiramisu',
  poultry: 'chicken turkey duck goose hen wing drumstick',
  meat: 'beef steak pork lamb veal ham bacon sausage meatball meatloaf brisket rib ribs burger',
  leaf: 'salad spinach kale lettuce cabbage slaw coleslaw greens chard arugula basil pesto herb',
  noodles: 'pasta spaghetti noodle noodles lasagna lasagne macaroni mac penne rigatoni linguine fettuccine ramen udon soba gnocchi ravioli tortellini',
  egg: 'egg omelette omelet frittata quiche shakshuka',
  root: 'carrot potato parsnip beet beetroot turnip radish squash pumpkin yam vegetable',
  cup: 'coffee tea latte cocoa smoothie lemonade juice milkshake',
}

const drawingsByWord = new Map(Object.entries(words).flatMap(([drawing, list]) => list.split(' ').map((word) => [word, drawing as CoverColour] as const)))

const borrowed: readonly CoverColour[] = ['mushroom', 'fish', 'bowl', 'egg', 'cup']

/** The word and what it may be the plain plural of. */
const listSingulars = (word: string) => [word, word.replace(/s$/, ''), word.replace(/es$/, ''), word.replace(/ies$/, 'y')]

/** FNV-1a. */
function hashText(text: string) {
  let hash = 0x811c9dc5
  for (let at = 0; at < text.length; at++) hash = Math.imul(hash ^ text.charCodeAt(at), 0x01000193)
  return hash >>> 0
}

/** The cover of a recipe with no photo: the same for the same title, everywhere. */
export function chooseCover(title: string): Cover {
  const plain = title.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
  for (const word of plain.split(/[^a-z]+/)) {
    const named = listSingulars(word).map((singular) => drawingsByWord.get(singular)).find(Boolean)
    if (named) return { drawing: named, colour: named }
  }
  const hash = hashText(title.trim().toLowerCase())
  return { drawing: hash % 2 ? 'pot' : 'plate', colour: borrowed[(hash >>> 1) % borrowed.length]! }
}
