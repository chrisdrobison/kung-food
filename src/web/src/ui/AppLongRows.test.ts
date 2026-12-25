import { h, nextTick, ref } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import { stubRowsInView } from '@/test/rowsInView'
import AppLongRows from './AppLongRows.vue'

interface Row {
  id: string
  name: string
}
const makeRows = (count: number): Row[] => Array.from({ length: count }, (_, at) => ({ id: `row-${at}`, name: `Row ${at}` }))

function mountList(items: Row[], props: Record<string, unknown> = {}) {
  const shown = ref(items)
  const app = mountApp(() =>
    h('ul', [
      h(
        AppLongRows as never,
        { items: shown.value, label: (row: Row) => row.name, ...props },
        { default: ({ item }: { item: Row }) => [h('li', { 'data-drawn': item.id }, [h('button', item.name)])] },
      ),
    ]),
  )
  const findRows = () => [...app.root.querySelectorAll<HTMLElement>('ul > li')]
  return { app, shown, findRows, readDrawn: () => findRows().flatMap((row) => row.dataset.drawn ?? []) }
}

const isAnyOf =
  (...names: string[]) =>
  (row: Element) =>
    names.includes(row.textContent ?? '')

let view: ReturnType<typeof stubRowsInView>
beforeEach(() => (view = stubRowsInView()))
afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('a long list', () => {
  it('draws its first rows and names every other one', () => {
    const list = mountList(makeRows(1000), { first: 2 })

    expect(list.readDrawn()).toEqual(['row-0', 'row-1'])
    expect(list.findRows()).toHaveLength(1000)
    expect(list.findRows()[999]!.textContent).toBe('Row 999')
  })

  it('draws the rows near the view and takes the others down again', async () => {
    const list = mountList(makeRows(50), { first: 2 })

    view.showOnly(isAnyOf('Row 30', 'Row 31'))
    await nextTick()

    expect(list.readDrawn()).toEqual(['row-30', 'row-31'])
  })

  it('never takes down the row that has the focus, nor the one it is told to keep', async () => {
    const list = mountList(makeRows(50), { first: 2, keep: 'row-40' })
    list.findRows()[1]!.querySelector('button')!.focus()

    view.showOnly(isAnyOf('Row 30'))
    await nextTick()

    expect(list.readDrawn()).toEqual(['row-1', 'row-30', 'row-40'])
  })

  it('starts from its first rows when a longer list takes its place', async () => {
    const list = mountList(makeRows(50).slice(40, 43), { first: 3 })

    list.shown.value = makeRows(50)
    await nextTick()

    expect(list.readDrawn()).toEqual(['row-0', 'row-1', 'row-2', 'row-40', 'row-41', 'row-42'])
  })

  it('leaves its rows as they are while it is paused', async () => {
    const pause = vi.fn(() => true)
    const list = mountList(makeRows(50), { first: 2, pause })

    view.showOnly(isAnyOf('Row 30'))
    await nextTick()
    expect(list.readDrawn()).toEqual(['row-0', 'row-1'])

    pause.mockReturnValue(false)
    await vi.waitFor(() => expect(list.readDrawn()).toEqual(['row-30']))
  })

  it('gives a row its last height when the list comes back', () => {
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ height: 137 } as DOMRect)
    vi.spyOn(HTMLElement.prototype, 'getClientRects').mockReturnValue([{}] as unknown as DOMRectList)
    const before = mountList(makeRows(50), { first: 2, remember: 'heights' })
    view.showOnly(isAnyOf('Row 30'))
    before.app.unmount()

    const after = mountList(makeRows(50), { first: 2, remember: 'heights' })

    expect(after.findRows()[30]!.style.minHeight).toBe('137px')
    expect(after.findRows()[31]!.style.minHeight).toBe('')
  })
})
