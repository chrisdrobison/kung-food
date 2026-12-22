import { describe, expect, it } from 'vitest'
import { parseSharedImport } from './sharedImport'

describe('parseSharedImport', () => {
  it('takes the page address from the shared text, as Chrome on Android sends it', () => {
    expect(parseSharedImport({ title: 'Lemon tart', text: 'https://example.org/lemon-tart' })).toEqual({
      source: 'url',
      url: 'https://example.org/lemon-tart',
      text: 'Lemon tart',
    })
  })

  it('prefers the url part over any address in the text', () => {
    expect(parseSharedImport({ url: 'https://example.org/tart', text: 'See https://example.org/other' })).toMatchObject({ url: 'https://example.org/tart' })
  })

  it('trims closing punctuation from an address found in the text and keeps the words', () => {
    expect(parseSharedImport({ text: 'Try this one: https://example.org/tart.' })).toEqual({
      source: 'url',
      url: 'https://example.org/tart',
      text: 'Try this one:',
    })
  })

  it.each(['.', ',', ';', ':', '!', '?', ')', ']', "'", '"'])('trims %s after an address in the text', (mark) => {
    expect(parseSharedImport({ text: `https://example.org/a${mark}` })).toMatchObject({ url: 'https://example.org/a' })
  })

  it('finds an address in the title when the text has none', () => {
    expect(parseSharedImport({ title: 'https://example.org/t', text: 'Nice' })).toMatchObject({ source: 'url', url: 'https://example.org/t' })
  })

  it('shares words with no address as pasted text, the title first and a blank line after it', () => {
    expect(parseSharedImport({ title: "Grandma's soup", text: '2 carrots\nBoil.' })).toEqual({
      source: 'text',
      text: "Grandma's soup\n\n2 carrots\nBoil.",
    })
  })

  it('does not repeat a title that is already the first line of the text', () => {
    expect(parseSharedImport({ title: 'Soup', text: 'Soup\n2 carrots' })).toEqual({ source: 'text', text: 'Soup\n2 carrots' })
  })

  it('treats blank parts as missing', () => {
    expect(parseSharedImport({ title: '  ', text: '', url: ' ' })).toBeNull()
    expect(parseSharedImport({ title: ' ', text: 'Just words' })).toEqual({ source: 'text', text: 'Just words' })
  })

  it.each(['ftp://example.org/x', 'javascript:alert(1)'])('takes no address from %s alone', (url) => {
    expect(parseSharedImport({ url })).toBeNull()
  })

  it('gives nothing when nothing was shared', () => {
    expect(parseSharedImport({})).toBeNull()
  })
})
