import { h } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppSortable from './AppSortable.vue'
import { buildSortAttributes, type SortMove } from './sortable'

const created = vi.hoisted(() => ({ options: [] as Record<string, unknown>[], destroy: vi.fn(), option: vi.fn() }))

vi.mock('sortablejs', () => ({
  default: {
    create: (_el: HTMLElement, options: Record<string, unknown>) => {
      created.options.push(options)
      return { destroy: created.destroy, option: created.option }
    },
  },
}))

type Handler = (event: unknown) => void

function mountList(onMove: (move: SortMove) => void = () => {}) {
  const wrapper = mountApp(() =>
    h('div', [
      h(AppSortable, { tag: 'ul', kind: 'ingredient', listId: 'one', onMove }, () =>
        ['a', 'b', 'c'].map((id) => h('li', { key: id, ...buildSortAttributes('ingredient', id) }, id)),
      ),
      h(AppSortable, { tag: 'ul', kind: 'ingredient', listId: 'two', onMove }, () => [h('li', { ...buildSortAttributes('ingredient', 'd') }, 'd')]),
    ]),
  )
  const lists = [...wrapper.root.querySelectorAll('ul')]
  const options = (at: number) => created.options[at] as { onStart: Handler; onEnd: Handler } & Record<string, unknown>
  return { wrapper, lists, options }
}

const order = (list: Element) => [...list.children].map((li) => li.textContent)

beforeEach(() => {
  created.options.length = 0
  created.destroy.mockClear()
  created.option.mockClear()
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('AppSortable', () => {
  it('lets only the handle of its own kind start a drag, with the same fallback for mouse and touch', () => {
    mountList()
    expect(created.options[0]).toMatchObject({
      group: 'ingredient',
      handle: '[data-sort-handle="ingredient"]',
      draggable: '[data-sort-kind="ingredient"]',
      forceFallback: true,
    })
  })

  it('puts the row back where Vue rendered it and reports the move from one list to another', () => {
    const moves: SortMove[] = []
    const { lists, options } = mountList((move) => moves.push(move))
    const one = lists[0] as HTMLElement
    const two = lists[1] as HTMLElement
    const item = one.children[1] as HTMLElement
    options(0).onStart({ item })
    two.insertBefore(item, null)
    options(0).onEnd({ item, from: one, to: two, oldDraggableIndex: 1, newDraggableIndex: 1 })

    expect(order(one)).toEqual(['a', 'b', 'c'])
    expect(order(two)).toEqual(['d'])
    expect(moves).toEqual([{ id: 'b', from: 'one', to: 'two', index: 1 }])
  })

  it('puts a row dragged to the end of its own list back in its place', () => {
    const moves: SortMove[] = []
    const { lists, options } = mountList((move) => moves.push(move))
    const one = lists[0]!
    const item = one.children[0] as HTMLElement
    options(0).onStart({ item })
    one.insertBefore(item, null)
    options(0).onEnd({ item, from: one, to: one, oldDraggableIndex: 0, newDraggableIndex: 2 })

    expect(order(one)).toEqual(['a', 'b', 'c'])
    expect(moves).toEqual([{ id: 'a', from: 'one', to: 'one', index: 2 }])
  })

  it('reports nothing when the row is dropped where it was', () => {
    const moves: SortMove[] = []
    const { lists, options } = mountList((move) => moves.push(move))
    const one = lists[0]!
    const item = one.children[2] as HTMLElement
    options(0).onStart({ item })
    options(0).onEnd({ item, from: one, to: one, oldDraggableIndex: 2, newDraggableIndex: 2 })
    expect(moves).toEqual([])
    expect(order(one)).toEqual(['a', 'b', 'c'])
  })

  it('does not animate for a person who asked for reduced motion, and animates otherwise', () => {
    vi.stubGlobal('matchMedia', () => ({ matches: true, addEventListener: () => {}, removeEventListener: () => {} }))
    mountList()
    expect(created.options[0]!.animation).toBe(0)

    created.options.length = 0
    vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }))
    mountList()
    expect(created.options[0]!.animation).toBeGreaterThan(0)
  })

  it('follows a change of the reduced-motion setting', () => {
    let notify: () => void = () => {}
    const query = { matches: false, addEventListener: (_: string, fn: () => void) => (notify = fn), removeEventListener: () => {} }
    vi.stubGlobal('matchMedia', () => query)
    mountList()
    query.matches = true
    notify()
    expect(created.option).toHaveBeenCalledWith('animation', 0)
  })

  it('lets go of the library when it goes away', () => {
    const { wrapper } = mountList()
    wrapper.unmount()
    expect(created.destroy).toHaveBeenCalledTimes(2)
  })
})
