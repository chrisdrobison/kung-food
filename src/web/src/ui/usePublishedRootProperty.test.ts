import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { usePublishedRootProperty } from './usePublishedRootProperty'

const readProperty = () => document.documentElement.style.getPropertyValue('--kf-test')

function mountPublisher() {
  const value = ref<string | null>(null)
  const wrapper = mount(
    defineComponent({
      setup() {
        usePublishedRootProperty('--kf-test', value)
        return () => h('div')
      },
    }),
  )
  return { value, wrapper }
}

describe('a property published on the root', () => {
  it('stays when one publisher takes it over from another', async () => {
    const first = mountPublisher()
    const second = mountPublisher()
    second.value.value = '2rem'
    await nextTick()

    first.value.value = '1rem'
    second.value.value = null
    await nextTick()
    expect(readProperty()).toBe('1rem')

    first.wrapper.unmount()
    second.wrapper.unmount()
    expect(readProperty()).toBe('')
  })
})
