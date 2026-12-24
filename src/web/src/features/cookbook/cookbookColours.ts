import type { CookbookColour } from '@/api'

/** The six colours a cookbook can have, in the order they are offered. */
export const cookbookColours: readonly CookbookColour[] = ['Green', 'Rust', 'Saffron', 'Blue', 'Cream', 'Plum']

/** The CSS values that fill a cookbook's colour and write on it; a neutral pair while the colour is not known. */
export const chooseBookPaint = (colour: CookbookColour | undefined) =>
  colour
    ? { fill: `var(--kf-book-${colour.toLowerCase()})`, ink: `var(--kf-book-${colour.toLowerCase()}-ink)` }
    : { fill: 'var(--kf-sunken)', ink: 'var(--kf-ink)' }
