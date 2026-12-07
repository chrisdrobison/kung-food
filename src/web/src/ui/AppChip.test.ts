import { h } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppChip from './AppChip.vue'

describe('AppChip', () => {
  it('states its status in words, whatever the tone', () => {
    for (const tone of ['neutral', 'good', 'caution', 'bad'] as const) {
      const wrapper = mountApp(() => h(AppChip, { label: 'Substitute', tone }))
      expect(wrapper.text()).toContain('Substitute')
    }
  })

  it('is not interactive', () => {
    const wrapper = mountApp(() => h(AppChip, { label: 'Have', tone: 'good', icon: 'lucide:check' }))
    expect(wrapper.root.querySelector('button, a, input, [tabindex]')).toBeNull()
  })
})
