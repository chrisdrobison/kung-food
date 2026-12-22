import { defineComponent, h, nextTick } from 'vue'
import { mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it } from 'vitest'
import { useRecipeViewSettings } from './useRecipeViewSettings'

function open(recipeId: string) {
  let view!: ReturnType<typeof useRecipeViewSettings>
  const wrapper = mount(defineComponent({ setup: () => ((view = useRecipeViewSettings(recipeId)), () => h('div')) }))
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

  it('start in the units last chosen on this device for a recipe not opened before, at 1x', async () => {
    const first = open('soup')
    first.view.scale.value = '2'
    first.view.units.value = 'weight'
    first.view.weightUnit.value = 'oz'
    await nextTick()

    const { view } = open('stew')
    expect([view.scale.value, view.units.value, view.weightUnit.value]).toEqual(['1', 'weight', 'oz'])
  })

  it('stay as they were for a recipe that has its own', async () => {
    localStorage.setItem('kf-recipe-view:stew', JSON.stringify({ scale: '1', units: 'us', weightUnit: 'g' }))
    open('soup').view.units.value = 'metric'
    await nextTick()

    expect(open('stew').view.units.value).toBe('us')
  })

  it('are not made the start of other recipes by a change of scale alone', async () => {
    open('soup').view.units.value = 'metric'
    await nextTick()
    localStorage.setItem('kf-recipe-view:stew', JSON.stringify({ scale: '1', units: 'us' }))
    open('stew').view.scale.value = '2'
    await nextTick()

    expect(open('pie').view.units.value).toBe('metric')
  })

  it('belong to one recipe and do not leak to another', async () => {
    const first = open('soup')
    first.view.scale.value = '3'
    await nextTick()
    expect(open('stew').view.scale.value).toBe('1')
  })

  it('keep a factor that came from setting servings, whatever fraction it is', () => {
    localStorage.setItem('kf-recipe-view:soup', JSON.stringify({ scale: '7/9', units: 'metric' }))
    const { view } = open('soup')
    expect([view.scale.value, view.units.value]).toEqual(['7/9', 'metric'])
  })

  it.each(['0', '3/0', '-2', '1.5', 'two', '1/2/3'])('fall back to the defaults when the stored scale %s is not a factor above zero', (stored) => {
    localStorage.setItem('kf-recipe-view:soup', JSON.stringify({ scale: stored }))
    expect(open('soup').view.scale.value).toBe('1')
  })

  it('keep the weight view like the other two and restore it', async () => {
    const first = open('soup')
    first.view.units.value = 'weight'
    await nextTick()
    expect(JSON.parse(localStorage.getItem('kf-recipe-view:soup')!)).toEqual({ scale: '1', units: 'weight', weightUnit: 'g' })
    first.wrapper.unmount()
    expect(open('soup').view.units.value).toBe('weight')
  })

  it('start the weight view in grams and restore ounces', async () => {
    const first = open('soup')
    expect(first.view.weightUnit.value).toBe('g')
    first.view.weightUnit.value = 'oz'
    await nextTick()
    first.wrapper.unmount()
    expect(open('soup').view.weightUnit.value).toBe('oz')
  })

  it('read a weight view kept before ounces existed as grams, and an unknown unit as grams', () => {
    localStorage.setItem('kf-recipe-view:soup', JSON.stringify({ scale: '2', units: 'weight' }))
    expect([open('soup').view.units.value, open('soup').view.weightUnit.value]).toEqual(['weight', 'g'])
    localStorage.setItem('kf-recipe-view:stew', JSON.stringify({ scale: '2', units: 'weight', weightUnit: 'stone' }))
    expect(open('stew').view.weightUnit.value).toBe('g')
  })

  it('fall back to the defaults when the stored units are not ones we offer', () => {
    localStorage.setItem('kf-recipe-view:soup', JSON.stringify({ scale: '2', units: 'imperial' }))
    const { view } = open('soup')
    expect([view.scale.value, view.units.value]).toEqual(['2', 'us'])
  })

  it('fall back to the defaults when the stored value is not readable', () => {
    localStorage.setItem('kf-recipe-view:soup', '{nope')
    expect(open('soup').view.scale.value).toBe('1')
  })
})
