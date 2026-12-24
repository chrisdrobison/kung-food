import { describe, expect, it } from 'vitest'
import { nameStepTimer, type CookStep } from './cookSteps'

const step = (text: string, links: [string, string][], group: string | null = null): CookStep => ({
  step: { id: text, text, links: links.map(([lineId, words]) => ({ lineId, start: text.indexOf(words), length: words.length })) },
  group,
})
const known = (lineId: string) => lineId !== 'gone'

describe('what a step timer is called', () => {
  it.each([
    ['the words of its one linked ingredient', step('Boil the rice.', [['rice', 'rice']]), 'Rice'],
    ['the first mention of an ingredient linked twice', step('Rinse the rice, then boil that basmati.', [['rice', 'rice'], ['rice', 'basmati']]), 'Rice'],
    ['its number with two linked ingredients', step('Boil rice and peas.', [['rice', 'rice'], ['peas', 'peas']]), 'Step 1'],
    ['its number and group with none', step('Wait.', [], 'Sauce'), 'Step 1 (Sauce)'],
    ['its number when the linked line is gone', step('Boil the rice.', [['gone', 'rice']]), 'Step 1'],
  ])('is %s', (_why, cookStep, name) => {
    expect(nameStepTimer([cookStep], known, 1)).toBe(name)
  })
})
