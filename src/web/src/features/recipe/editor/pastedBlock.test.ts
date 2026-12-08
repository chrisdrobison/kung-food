import { describe, expect, it } from 'vitest'
import { readPastedBlock } from './pastedBlock'

describe('reading a pasted block', () => {
  it('splits on any line break, trims and drops blank lines', () => {
    const block = readPastedBlock('  1 cup milk \r\n\r\n2 eggs\r3 tbsp sugar\n   \n')
    expect(block).toEqual({ lines: ['1 cup milk', '2 eggs', '3 tbsp sugar'], groups: [], rows: 3 })
  })

  it('strips list markers but keeps leading numbers', () => {
    const block = readPastedBlock('- 1 cup milk\n* 2 eggs\n• 3 tbsp sugar\n– salt\n▢ pepper\n□ oil\n[ ] flour\n[x] butter\n2 carrots')
    expect(block.lines).toEqual(['1 cup milk', '2 eggs', '3 tbsp sugar', 'salt', 'pepper', 'oil', 'flour', 'butter', '2 carrots'])
  })

  it('makes a group of each heading that ends with a colon', () => {
    const block = readPastedBlock('1 cup flour\nFor the sauce:\n2 tbsp oil\n1 garlic clove\nTopping:\nbasil')
    expect(block.lines).toEqual(['1 cup flour'])
    expect(block.groups).toEqual([
      { name: 'For the sauce', lines: ['2 tbsp oil', '1 garlic clove'] },
      { name: 'Topping', lines: ['basil'] },
    ])
  })

  it('treats a line written in capitals as a heading, keeping its case', () => {
    expect(readPastedBlock('SAUCE\n2 tbsp oil').groups).toEqual([{ name: 'SAUCE', lines: ['2 tbsp oil'] }])
  })

  it('does not treat a single capital letter or a line with a quantity as a heading', () => {
    expect(readPastedBlock('A\n2 TBSP OIL').groups).toEqual([])
  })

  it('treats a Markdown heading as a heading, without its marks or colon', () => {
    const block = readPastedBlock('## Marinade:\nsoy sauce\n# Dressing\nlime')
    expect(block.groups).toEqual([
      { name: 'Marinade', lines: ['soy sauce'] },
      { name: 'Dressing', lines: ['lime'] },
    ])
  })

  it('does not take a line with a quantity that ends in a colon for a heading', () => {
    const block = readPastedBlock('1 cup milk:\n1/0 cup mystery:\n2 eggs')
    expect(block.groups).toEqual([])
    expect(block.lines).toHaveLength(3)
  })

  it('makes an empty group of a heading followed by another heading or the end', () => {
    const block = readPastedBlock('Sauce:\nTopping:\nbasil\nGarnish:')
    expect(block.groups).toEqual([
      { name: 'Sauce', lines: [] },
      { name: 'Topping', lines: ['basil'] },
      { name: 'Garnish', lines: [] },
    ])
  })

  it('counts headings and lines as rows', () => {
    expect(readPastedBlock('Sauce:\n2 tbsp oil').rows).toBe(2)
    expect(readPastedBlock('  \n2 tbsp oil\n').rows).toBe(1)
  })
})
