import { describe, expect, it } from 'vitest'
import { groupByType } from './shoppingTypes'

const fold = (...groups: [string | null, string[]][]) =>
  groupByType(
    groups.map(([aisle, things]) => ({ aisle, things })),
    (group) => group.things,
  ).map((type) => [type.title, type.things])

describe('the types a member shops by', () => {
  it('puts canned beans, flour and a spice under Cupboard, grains and cans first', () => {
    expect(fold(['SpicesAndSeasonings', ['cumin']], ['CannedAndJarred', ['beans']], ['BakingAndSweeteners', ['flour']], ['GrainsAndPasta', ['rice']])).toEqual([
      ['Cupboard', ['rice', 'beans', 'flour', 'cumin']],
    ])
  })

  it('orders the types, and puts what has no group or an unknown one under Other', () => {
    expect(
      fold([null, ['glitter']], ['WineAndSpirits', ['sherry']], ['Bakery', ['bread']], ['Frozen', ['peas']], ['MeatAndSeafood', ['lamb']], ['DairyAndEggs', ['milk']], ['Produce', ['lime']], ['Beverages', ['juice']]),
    ).toEqual([
      ['Produce', ['lime']],
      ['Dairy', ['milk']],
      ['Meat and fish', ['lamb']],
      ['Bakery', ['bread']],
      ['Drinks', ['juice', 'sherry']],
      ['Other', ['glitter', 'peas']],
    ])
  })

  it('leaves out a type with nothing in it', () => {
    expect(fold(['Produce', []])).toEqual([])
  })
})
