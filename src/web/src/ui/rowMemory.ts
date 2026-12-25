import { shallowRef } from 'vue'

/** How high the rows of a list were when last drawn, so a row that is not drawn holds the same room. */
export interface RowMemory {
  width: number
  heights: Map<string, number>
  /** For a row never drawn: the average of the drawn ones. */
  usual: ReturnType<typeof shallowRef<number | null>>
}

const makeMemory = (): RowMemory => ({ width: 0, heights: new Map(), usual: shallowRef(null) })
const kept = new Map<string, RowMemory>()

/** The memory kept under a name for as long as the app is open, or a new one when there is no name. */
export function recallRows(name: string | undefined): RowMemory {
  if (!name) return makeMemory()
  const memory = kept.get(name) ?? makeMemory()
  kept.set(name, memory)
  return memory
}
