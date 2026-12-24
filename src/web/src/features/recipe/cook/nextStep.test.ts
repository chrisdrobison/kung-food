import { describe, expect, it } from 'vitest'
import { describeNextStep } from './nextStep'

describe('what comes next', () => {
  it.each([
    ['Bruise the lemongrass. Stir.', 'Then bruise the lemongrass'],
    ['Then add the basil.', 'Then add the basil'],
    ['Add 1.5 cups of stock and stir. Cover.', 'Then add 1.5 cups of stock and stir'],
    ['Stir in the basil\nServe at once', 'Then stir in the basil'],
    ['BBQ the corn until charred.', 'Then BBQ the corn until charred'],
    ['I like to rest it here. Slice.', 'Then I like to rest it here'],
    ['Is it set? Lift it out.', 'Then is it set?'],
    ['Serve hot', 'Then serve hot'],
    ['   ', ''],
  ])('cuts %j to %j', (text, words) => {
    expect(describeNextStep(text)).toBe(words)
  })
})
