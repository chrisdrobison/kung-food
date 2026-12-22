import { describe, expect, it } from 'vitest'
import { getInitials } from './initials'

describe('getInitials', () => {
  it.each([
    ['Casey Cook', 'CC'],
    ['casey cook', 'CC'],
    ['Cook', 'C'],
    ['Casey Anne Cook', 'CC'],
    ['  Casey   Cook  ', 'CC'],
    ['山田 太郎', '山太'],
    ['Élodie Ångström', 'ÉÅ'],
    ['', ''],
    ['   ', ''],
    [undefined, ''],
  ])('%j gives %j', (name, expected) => {
    expect(getInitials(name)).toBe(expected)
  })
})
