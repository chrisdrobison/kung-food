import { h } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppToggleChip from './AppToggleChip.vue'

const mountChip = (props: Record<string, unknown> = {}) => {
  const onToggle = vi.fn()
  const wrapper = mountApp(() => h(AppToggleChip, { label: 'dinner', pressed: false, onToggle, ...props }))
  return { onToggle, el: wrapper.root.querySelector('button')!, root: wrapper.root }
}

describe('AppToggleChip', () => {
  it('says whether it is on and toggles on a click', () => {
    const { el, onToggle } = mountChip({ pressed: true })
    expect(el.getAttribute('aria-pressed')).toBe('true')
    el.click()
    expect(onToggle).toHaveBeenCalledTimes(1)
  })

  it('puts its count in its name', () => {
    expect(mountChip({ count: 8 }).el.getAttribute('aria-label')).toBe('dinner (8)')
  })

  it('can show an icon', () => {
    expect(mountChip({ icon: 'lucide:book' }).root.querySelector('svg, [class*="i-lucide"], .iconify')).not.toBeNull()
  })
})
