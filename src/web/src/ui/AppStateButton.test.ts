import { h } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppStateButton from './AppStateButton.vue'

const button = (props: Record<string, unknown> = {}) => {
  const onClick = vi.fn()
  const wrapper = mountApp(() => h(AppStateButton, { label: 'Low', name: 'Peas: Low', tone: 'caution', onClick, ...props }))
  return { onClick, el: wrapper.root.querySelector('button')! }
}

describe('AppStateButton', () => {
  it('shows its word and is named by the label it is given', () => {
    const { el } = button()

    expect(el.textContent?.trim()).toBe('Low')
    expect(el.getAttribute('aria-label')).toBe('Peas: Low')
    expect(el.type).toBe('button')
  })

  it('activates on click and not when disabled', () => {
    const { el, onClick } = button()
    el.click()
    expect(onClick).toHaveBeenCalledTimes(1)

    const off = button({ disabled: true })
    off.el.click()
    expect(off.onClick).not.toHaveBeenCalled()
  })
})
