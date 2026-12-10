import { describe, expect, it } from 'vitest'
import { findStepTimes } from './stepTimes'

/** What a step's text offers, as [the words matched, seconds, upper end of a range]. */
const offered = (text: string) => findStepTimes(text).map((t) => [text.slice(t.start, t.start + t.length), t.seconds, t.upper])

const found: [string, [string, number, number?][]][] = [
  ['Simmer for 30 minutes.', [['30 minutes', 1800]]],
  ['Simmer for 30 MINUTES.', [['30 MINUTES', 1800]]],
  ['Simmer for 1 minute.', [['1 minute', 60]]],
  ['Simmer 20 mins, then stir.', [['20 mins', 1200]]],
  ['Simmer 20 min.', [['20 min', 1200]]],
  ['Whisk for 45 seconds.', [['45 seconds', 45]]],
  ['Whisk 45 secs then rest.', [['45 secs', 45]]],
  ['Whisk 45 sec.', [['45 sec', 45]]],
  ['Roast for 2 hours.', [['2 hours', 7200]]],
  ['Roast for 2 hrs.', [['2 hrs', 7200]]],
  ['Roast for 1 hr.', [['1 hr', 3600]]],
  ['Roast for 3 h.', [['3 h', 10800]]],
  ['Chill 30min.', [['30min', 1800]]],
  ['A 30-minute simmer.', [['30-minute', 1800]]],
  ['Simmer for five minutes.', [['five minutes', 300]]],
  ['Rest for Twelve minutes.', [['Twelve minutes', 720]]],
  ['Bake for one hour.', [['one hour', 3600]]],
  ['Stir for a minute.', [['a minute', 60]]],
  ['Rest for an hour.', [['an hour', 3600]]],
  ['Rest for an hour before slicing.', [['an hour', 3600]]],
  ['Stir for a minute, then taste.', [['a minute', 60]]],
  ['Cook for half an hour.', [['half an hour', 1800]]],
  ['Cook for a half hour.', [['a half hour', 1800]]],
  ['Cook for a quarter of an hour.', [['a quarter of an hour', 900]]],
  ['Cook for three quarters of an hour.', [['three quarters of an hour', 2700]]],
  ['Bake for an hour and a half.', [['an hour and a half', 5400]]],
  ['Bake for 2 hours and a half.', [['2 hours and a half', 10800]]],
  ['Bake 2 and a half hours.', [['2 and a half hours', 9000]]],
  ['Bake for 1 1/2 hours.', [['1 1/2 hours', 5400]]],
  ['Bake for 1½ hours.', [['1½ hours', 5400]]],
  ['Bake for 1.5 hours.', [['1.5 hours', 5400]]],
  ['Bake for 1/2 hour.', [['1/2 hour', 1800]]],
  ['Bake for 1 hour 15 minutes.', [['1 hour 15 minutes', 4500]]],
  ['Bake for 1 hr and 15 min.', [['1 hr and 15 min', 4500]]],
  ['Bake for 1 hour, 15 minutes, then rest.', [['1 hour, 15 minutes', 4500]]],
  ['Simmer 2 minutes 30 seconds.', [['2 minutes 30 seconds', 150]]],
  ['Simmer for 8 to 10 minutes.', [['8 to 10 minutes', 480, 600]]],
  ['Simmer for 8-10 minutes.', [['8-10 minutes', 480, 600]]],
  ['Simmer for 8–10 min.', [['8–10 min', 480, 600]]],
  ['Simmer for 8 or 9 minutes.', [['8 or 9 minutes', 480, 540]]],
  ['Simmer for five to ten minutes.', [['five to ten minutes', 300, 600]]],
  ['Bake for 1 to 1 1/2 hours.', [['1 to 1 1/2 hours', 3600, 5400]]],
  ['Fry 30 to 45 seconds a side.', [['30 to 45 seconds', 30, 45]]],
  ['Simmer 10 minutes, then add the peas and cook 3 more minutes.', [['10 minutes', 600]]],
  [
    'Sear 2 minutes a side, then rest for 10 minutes.',
    [
      ['2 minutes', 120],
      ['10 minutes', 600],
    ],
  ],
  ['Bake at 180 degrees for 25 minutes.', [['25 minutes', 1500]]],
  ['Preheat to 350°F, then bake 20 to 25 minutes.', [['20 to 25 minutes', 1200, 1500]]],
  [
    'Stir for 1 minute 30 sec, then 2 minutes.',
    [
      ['1 minute 30 sec', 90],
      ['2 minutes', 120],
    ],
  ],
]

const none = [
  'Bake at 180 degrees.',
  'Heat the oven to 350°F.',
  'Set the oven to gas mark 4.',
  'Add 2 cups of stock.',
  'Add 2 tablespoons of oil.',
  'Follow step 3 above.',
  'Take the 3rd tray.',
  'Cook the second batch.',
  'Add a second time, gently.',
  'Add a minute amount of salt.',
  'Add a second helping of rice.',
  'Go back for seconds.',
  'Cut into 1 m lengths.',
  'Cut a 2 m cord.',
  'Add 3 s of spice.',
  'Mince 2 cloves of garlic.',
  'Use 2 minced shallots.',
  'Add 0 minutes of rest.',
  'Rest for 0 hours.',
  'Rest for 25 hours.',
  'Rest for 90000 seconds.',
  'Slice 2 hot peppers.',
  'Serve in 12 portions.',
  'Wait a few minutes.',
  'Wait several minutes.',
  'Wait an hourglass.',
]

describe('finding times in a step', () => {
  it.each(found)('finds the times in %s', (text, expected) => {
    expect(offered(text)).toEqual(expected.map(([words, seconds, upper]) => [words, seconds, upper ?? null]))
  })

  it.each(none)('offers nothing for %s', (text) => {
    expect(findStepTimes(text)).toEqual([])
  })

  it('reports where each time sits so the step can be cut around it', () => {
    const text = 'Bake at 180 degrees for 25 minutes, then rest 5 minutes.'
    const times = findStepTimes(text)
    expect(times).toHaveLength(2)
    expect(text.slice(times[0]!.start, times[0]!.start + times[0]!.length)).toBe('25 minutes')
    expect(times[1]!.start).toBe(text.lastIndexOf('5 minutes'))
  })

  it('keeps the upper end of a range for the label and starts at the lower end', () => {
    expect(findStepTimes('Simmer 8 to 10 minutes.')).toEqual([{ start: 7, length: 15, seconds: 480, upper: 600 }])
  })

  it('has at least forty cases', () => {
    expect(found.length + none.length).toBeGreaterThanOrEqual(40)
  })
})
