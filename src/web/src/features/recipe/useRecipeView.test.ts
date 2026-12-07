import { defineComponent, h, nextTick } from 'vue'
import { mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'
import { useRecipeView } from './useRecipeView'

function open(recipeId: string) {
  let view!: ReturnType<typeof useRecipeView>
  const wrapper = mount(defineComponent({ setup: () => ((view = useRecipeView(recipeId)), () => h('div')) }))
  return { view, wrapper }
}

beforeEach(() => localStorage.clear())

describe('the chosen scale and units of a recipe', () => {
  it('start at 1x and US', () => {
    const { view } = open('soup')
    expect([view.scale.value, view.units.value]).toEqual(['1', 'us'])
  })

  it('are restored the next time the recipe opens', async () => {
    const first = open('soup')
    first.view.scale.value = '2'
    first.view.units.value = 'metric'
    await nextTick()
    first.wrapper.unmount()
    const second = open('soup')
    expect([second.view.scale.value, second.view.units.value]).toEqual(['2', 'metric'])
  })

  it('belong to one recipe and do not leak to another', async () => {
    const first = open('soup')
    first.view.scale.value = '3'
    await nextTick()
    expect(open('stew').view.scale.value).toBe('1')
  })

  it('fall back to the defaults when the stored value is not one we offer', () => {
    localStorage.setItem('kf-recipe-view:soup', JSON.stringify({ scale: '7/9', units: 'imperial' }))
    const { view } = open('soup')
    expect([view.scale.value, view.units.value]).toEqual(['1', 'us'])
  })

  it('fall back to the defaults when the stored value is not readable', () => {
    localStorage.setItem('kf-recipe-view:soup', '{nope')
    expect(open('soup').view.scale.value).toBe('1')
  })
})
