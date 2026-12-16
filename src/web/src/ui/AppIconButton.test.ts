import { h } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppIconButton from './AppIconButton.vue'

const iconButton = (props: Record<string, unknown> = {}) => {
  const onClick = vi.fn()
  const wrapper = mountApp(() => h(AppIconButton, { icon: 'lucide:x', label: 'Close the panel', onClick, ...props }))
  return { onClick, el: wrapper.root.querySelector('button')! }
}

describe('AppIconButton', () => {
  it('is named by its label, for a screen reader and as a tooltip', () => {
    const { el } = iconButton()
    expect(el.getAttribute('aria-label')).toBe('Close the panel')
    expect(el.getAttribute('title')).toBe('Close the panel')
    expect(el.type).toBe('button')
  })

  it('activates on click', () => {
    const { el, onClick } = iconButton()
    el.click()
    expect(onClick).toHaveBeenCalledTimes(1)
  })

  it('does not activate when disabled', () => {
    const { el, onClick } = iconButton({ disabled: true })
    el.click()
    expect(onClick).not.toHaveBeenCalled()
  })

  it('is a link named by its label when it goes to a page', () => {
    const wrapper = mountApp(() => h(AppIconButton, { icon: 'lucide:x', label: 'Open the page', to: '/api/x', external: true }))
    const link = wrapper.root.querySelector('a')!
    expect(link.getAttribute('aria-label')).toBe('Open the page')
  })

  it('can be filled and full height, and can show how many things it has on', () => {
    const { el } = iconButton({ variant: 'primary', full: true, badge: 2 })
    expect(el.className).toContain('min-h-(--kf-control)')
    expect(el.className).not.toContain('min-h-(--kf-control-sm)')
    expect(el.textContent?.trim()).toBe('2')
  })
})
