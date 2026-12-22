export interface SortMove {
  id: string
  from: string
  to: string
  index: number
}

export const buildSortAttributes = (kind: string, id: string) => ({ 'data-sort-kind': kind, 'data-sort-id': id })
