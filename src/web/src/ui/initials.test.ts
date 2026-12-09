import { describe, expect, it } from 'vitest'
import { initialsOf } from './initials'

describe('initialsOf', () => {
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
    expect(initialsOf(name)).toBe(expected)
  })
})
