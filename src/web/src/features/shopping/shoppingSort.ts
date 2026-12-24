export type ShoppingSort = 'type' | 'dinner'

const key = 'kf-shopping-sort'

export function readShoppingSort(): ShoppingSort {
  try {
    return localStorage.getItem(key) === 'dinner' ? 'dinner' : 'type'
  } catch {
    return 'type'
  }
}

export function keepShoppingSort(sort: ShoppingSort) {
  try {
    localStorage.setItem(key, sort)
  } catch {
    // The choice then lasts only until the page closes.
  }
}
