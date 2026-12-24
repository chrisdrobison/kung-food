import { describe, expect, it } from 'vitest'
import { addMinuteTo, createStartedTimer, getMillisecondsLeft } from './cookTimers'

describe('one more minute', () => {
  it('runs a finished timer again for exactly a minute from now', () => {
    const done = { ...createStartedTimer(1, 0, 5, 600, 0), state: 'done' as const }

    const again = addMinuteTo(done, 900_000)

    expect(again.state).toBe('running')
    expect(getMillisecondsLeft(again, 900_000)).toBe(60_000)
  })
})
