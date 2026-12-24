import { reactive } from 'vue'
import { describe, expect, it } from 'vitest'
import { createEditHistory } from './editHistory'

function start() {
  const state = reactive({ title: 'Soup', tags: [] as string[] })
  const history = createEditHistory({
    capture: () => ({ title: state.title, tags: [...state.tags] }),
    restore: (kept) => Object.assign(state, { title: kept.title, tags: [...kept.tags] }),
    isSame: (kept) => kept.title === state.title && kept.tags.join() === state.tags.join(),
  })
  const typeTitle = (text: string) => history.type('title', () => (state.title = text))
  const addTag = (tag: string) => history.change(() => state.tags.push(tag), 'tags')
  return { state, history, typeTitle, addTag }
}

describe('the edit history', () => {
  it('takes changes back one at a time, newest first, and says what each touched', () => {
    const { state, history, typeTitle, addTag } = start()
    typeTitle('Stew')
    addTag('Winter')
    expect(history.changes.value).toBe(2)

    expect(history.undo()).toEqual({ target: 'tags' })
    expect(state).toEqual({ title: 'Stew', tags: [] })
    history.undo()
    expect(state.title).toBe('Soup')
    expect(history.undo()).toBeNull()
  })

  it('counts typing in one field as one change until the field is left', () => {
    const { state, history, typeTitle } = start()
    typeTitle('S')
    typeTitle('St')
    typeTitle('Stew')
    expect(history.changes.value).toBe(1)

    history.leave('title')
    typeTitle('Stews')
    expect(history.changes.value).toBe(2)
    history.undo()
    expect(state.title).toBe('Stew')
  })

  it('ignores leaving a field other than the one being typed in', () => {
    const { history, typeTitle } = start()
    typeTitle('Stew')
    history.leave('note')
    typeTitle('Stews')
    expect(history.changes.value).toBe(1)
  })

  it('counts nothing for text typed back to what it was', () => {
    const { history, typeTitle } = start()
    typeTitle('Sou')
    typeTitle('Soup')
    expect(history.changes.value).toBe(0)
    history.leave('title')
    expect(history.undo()).toBeNull()
  })

  it('counts nothing for something started and left empty, and one change once it is typed in', () => {
    const { state, history } = start()
    history.start('tag', () => undefined)
    expect(history.changes.value).toBe(0)
    history.type('tag', () => state.tags.push('a'))
    expect(history.changes.value).toBe(1)
  })

  it('records no change that changed nothing', () => {
    const { history } = start()
    history.change(() => undefined)
    expect(history.changes.value).toBe(0)
  })

  it('knows when the last change is typing still in its field', () => {
    const { history, typeTitle, addTag } = start()
    expect(history.isTyping()).toBe(false)
    history.start('title', () => undefined)
    expect(history.isTyping()).toBe(false)
    typeTitle('Stew')
    expect(history.isTyping()).toBe(true)
    addTag('Winter')
    expect(history.isTyping()).toBe(false)
  })

  it('forgets everything when cleared', () => {
    const { history, addTag } = start()
    addTag('Winter')
    history.clear()
    expect(history.changes.value).toBe(0)
    expect(history.undo()).toBeNull()
  })
})
