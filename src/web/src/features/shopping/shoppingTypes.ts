// The API's groups, in the order they are listed within each type. A group not named here is Other.
const types = [
  { title: 'Produce', groups: ['Produce'] },
  { title: 'Dairy', groups: ['DairyAndEggs'] },
  { title: 'Meat and fish', groups: ['MeatAndSeafood'] },
  { title: 'Bakery', groups: ['Bakery'] },
  {
    title: 'Cupboard',
    groups: ['GrainsAndPasta', 'CannedAndJarred', 'BakingAndSweeteners', 'SpicesAndSeasonings', 'OilsAndVinegars', 'CondimentsAndSauces', 'NutsAndDriedFruit'],
  },
  { title: 'Drinks', groups: ['Beverages', 'WineAndSpirits'] },
]
const other = 'Other'
const order = types.flatMap((type) => type.groups)

export interface ShoppingType<T> {
  title: string
  things: T[]
}

/** Folds the API's groups into the types a member shops by, in their order, leaving out a type with nothing in it. */
export function groupByType<G extends { aisle?: string | null }, T>(groups: readonly G[], listThings: (group: G) => readonly T[]): ShoppingType<T>[] {
  const findPlace = (group: G) => {
    const at = order.indexOf(group.aisle ?? '')
    return at < 0 ? order.length : at
  }
  const sorted = [...groups].sort((a, b) => findPlace(a) - findPlace(b))
  return [...types, { title: other, groups: [] as string[] }]
    .map((type) => ({
      title: type.title,
      things: sorted
        .filter((group) => (type.title === other ? findPlace(group) === order.length : type.groups.includes(group.aisle ?? '')))
        .flatMap(listThings),
    }))
    .filter((type) => type.things.length > 0)
}
