import { describe, expect, it } from 'vitest'
import { findModelNote, formatFileSize, readImportBox } from './importBox'

describe('what the box holds', () => {
  it.each(['', '   ', '\n\n'])('is nothing for %j', (typed) => {
    expect(readImportBox(typed)).toEqual({ kind: 'empty' })
  })

  it.each([
    ['https://weeknightbowl.example/gnocchi', 'https://weeknightbowl.example/gnocchi'],
    ['  HTTP://weeknightbowl.example/gnocchi \n', 'HTTP://weeknightbowl.example/gnocchi'],
    ['weeknightbowl.example/gnocchi', 'https://weeknightbowl.example/gnocchi'],
    ['www.weeknightbowl.example', 'https://www.weeknightbowl.example'],
  ])('is one address for %j', (typed, address) => {
    expect(readImportBox(typed)).toEqual({ kind: 'link', address, host: 'weeknightbowl.example' })
  })

  it.each([
    ['weeknightbowl.example?page=2', 'weeknightbowl.example'],
    ['weeknightbowl.example:8080/x', 'weeknightbowl.example'],
    ['weeknightbowl.example#a', 'weeknightbowl.example'],
  ])('is one address for %j, with what follows straight after the host', (typed, host) => {
    expect(readImportBox(typed)).toEqual({ kind: 'link', address: `https://${typed}`, host })
  })

  it.each([
    ['https://www.crème.example/tarte', 'https://www.crème.example/tarte', 'crème.example'],
    ['käsespätzle.example', 'https://käsespätzle.example', 'käsespätzle.example'],
    ['https://crème.example:8080?x=1', 'https://crème.example:8080?x=1', 'crème.example'],
    ['https://cook@crème.example/tarte', 'https://cook@crème.example/tarte', 'xn--crme-6oa.example'],
    ['cre\u0300me.example/cre\u0300me', 'https://cre\u0300me.example/cre\u0300me', 'cr\u00e8me.example'],
    ['soup.xn--p1ai/x', 'https://soup.xn--p1ai/x', 'soup.xn--p1ai'],
  ])('shows the host of %j as typed, and sends the address unchanged', (typed, address, host) => {
    expect(readImportBox(typed)).toEqual({ kind: 'link', address, host })
  })

  it.each(['https://good.example\u2044login.evil.example/x', 'https://good.example\u2215login.evil.example/x', 'https://\u0430pple.example', 'суп.рф/борщ', 'खाना.भारत'])(
    'shows the xn-- form of a host of %j, which is not all Latin letters',
    (typed) => {
      const read = readImportBox(typed)

      const address = typed.startsWith('https://') ? typed : `https://${typed}`
      expect(read).toEqual({ kind: 'link', address, host: new URL(address).hostname })
      expect(new URL(address).hostname).toContain('xn--')
    },
  )

  it.each(['https://', 'HTTP://', 'https://['])('is no address and no text for %j', (typed) => {
    expect(readImportBox(typed)).toEqual({ kind: 'notAddress' })
  })

  it.each(['2.5', 'salt.', 'e.g.', 'flour'])('is text, not an address, for %j', (typed) => {
    expect(readImportBox(typed)).toEqual({ kind: 'text', lines: 1 })
  })

  it('counts the lines of text that are not blank, also when one is an address', () => {
    expect(readImportBox('Gnocchi\n\nhttps://weeknightbowl.example/gnocchi\n2 cups flour\n')).toEqual({ kind: 'text', lines: 3 })
  })

  it('is text for two addresses on one line', () => {
    expect(readImportBox('https://a.example https://b.example')).toEqual({ kind: 'text', lines: 1 })
  })
})

describe('a chosen file', () => {
  it.each([
    [512, '512 bytes'],
    [2048, '2 KB'],
    [3 * 1024 * 1024 + 200_000, '3.2 MB'],
  ])('says %i bytes as %s', (bytes, words) => {
    expect(formatFileSize(bytes)).toBe(words)
  })

  it.each([
    ['card.JPG', 'A photo is sent to an AI model.'],
    ['card.heic', 'A photo is sent to an AI model.'],
    ['stew.pdf', 'A scan is sent to an AI model.'],
    ['stew.docx', 'A scan is sent to an AI model.'],
    ['library.paprikarecipes', undefined],
    ['notes.doc', undefined],
  ])('says who reads %s', (name, words) => {
    expect(findModelNote(name)).toBe(words)
  })
})
