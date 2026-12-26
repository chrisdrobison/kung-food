import { describe, expect, it } from 'vitest'
import { nameStepTimer, type CookStep } from './cookSteps'

const step = (text: string, links: [string, string][], group: string | null = null): CookStep => ({
  step: { id: text, text, links: links.map(([lineId, words]) => ({ lineIds: [lineId], start: text.indexOf(words), length: words.length })) },
  group,
})
/** A step whose links the app found, each with the lines it could be. */
const stepFound = (text: string, mentions: [string[], string][]): CookStep => ({
  step: { id: text, text, links: mentions.map(([lineIds, words]) => ({ lineIds, start: text.indexOf(words), length: words.length, found: true })) },
  group: null,
})
const known = (lineId: string) => lineId !== 'gone'

describe('what a step timer is called', () => {
  it.each([
    ['the words of its one linked ingredient', step('Boil the rice.', [['rice', 'rice']]), 'Rice'],
    ['the first mention of an ingredient linked twice', step('Rinse the rice, then boil that basmati.', [['rice', 'rice'], ['rice', 'basmati']]), 'Rice'],
    ['its number with two linked ingredients', step('Boil rice and peas.', [['rice', 'rice'], ['peas', 'peas']]), 'Step 1'],
    ['its number and group with none', step('Wait.', [], 'Sauce'), 'Step 1 (Sauce)'],
    ['its number when the linked line is gone', step('Boil the rice.', [['gone', 'rice']]), 'Step 1'],
    ['the words of the one ingredient found in it', stepFound('Boil the basmati, then drain the rice.', [[['rice'], 'basmati'], [['rice'], 'rice']]), 'Basmati'],
    ['its number when a found mention could be either of two lines', stepFound('Melt the butter.', [[['butter', 'more'], 'butter']]), 'Step 1'],
    ['named by a link made by hand, whatever else is found', { step: { id: 'a', text: 'Boil rice and peas.', links: [{ lineIds: ['rice'], start: 5, length: 4 }, { lineIds: ['peas'], start: 14, length: 4, found: true }] }, group: null } as CookStep, 'Rice'],
  ])('is %s', (_why, cookStep, name) => {
    expect(nameStepTimer([cookStep], known, 1)).toBe(name)
  })
})
