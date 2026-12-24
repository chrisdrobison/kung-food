import Sortable from 'sortablejs'

export interface SortMove {
  id: string
  from: string
  to: string
  index: number
}

export const buildSortAttributes = (kind: string, id: string) => ({ 'data-sort-kind': kind, 'data-sort-id': id })

/** Whether a row is being dragged now, when the list must not change under it. */
export const isDragging = () => Boolean(Sortable.active)
