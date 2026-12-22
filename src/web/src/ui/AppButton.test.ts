import { h } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppButton from './AppButton.vue'

const mountButton = (props: Record<string, unknown> = {}) => {
  const onClick = vi.fn()
  const wrapper = mountApp(() => h(AppButton, { label: 'Save', onClick, ...props }))
  return { onClick, el: wrapper.root.querySelector('button')! }
}

describe('AppButton', () => {
  it('is a button named by its label', () => {
    const { el } = mountButton()
    expect(el.textContent?.trim()).toBe('Save')
    expect(el.type).toBe('button')
  })

  it('activates on click', () => {
    const { el, onClick } = mountButton()
    el.click()
    expect(onClick).toHaveBeenCalledTimes(1)
  })

  it('is styled as destructive when its variant is danger', () => {
    expect(mountButton({ variant: 'danger' }).el.className).toMatch(/error/)
    expect(mountButton().el.className).not.toMatch(/error/)
  })

  it('is reachable by keyboard focus', () => {
    const { el } = mountButton()
    el.focus()
    expect(document.activeElement).toBe(el)
  })

  it('does not activate when disabled', () => {
    const { el, onClick } = mountButton({ disabled: true })
    el.click()
    expect(el.disabled).toBe(true)
    expect(onClick).not.toHaveBeenCalled()
  })

  it('does not activate while loading', () => {
    const { el, onClick } = mountButton({ loading: true })
    el.click()
    expect(el.disabled).toBe(true)
    expect(onClick).not.toHaveBeenCalled()
  })

  it('is a plain link to a page the server answers when external, which the router never takes', () => {
    const wrapper = mountApp(() => h(AppButton, { label: 'Go', to: '/api/somewhere?x=%2Fa', external: true }))
    const link = wrapper.root.querySelector('a')!
    expect(link.getAttribute('href')).toBe('/api/somewhere?x=%2Fa')
    expect(link.textContent?.trim()).toBe('Go')
  })

  it('submits a form when its type is submit', () => {
    const onSubmit = vi.fn((e: Event) => e.preventDefault())
    const wrapper = mountApp(() => h('form', { onSubmit }, [h(AppButton, { label: 'Go', type: 'submit' })]))
    wrapper.root.querySelector('button')!.click()
    expect(onSubmit).toHaveBeenCalledTimes(1)
  })
})
