import { h } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppAlert from './AppAlert.vue'

const mountAlert = (props: Record<string, unknown>, text = 'That did not work.') =>
  mountApp(() => h(AppAlert, props, { default: () => text }))

describe('AppAlert', () => {
  it('announces an error to assistive technology, in words and not colour alone', () => {
    const wrapper = mountAlert({ title: 'Could not sign in' })
    const region = wrapper.root.querySelector('[role="alert"]')!
    expect(region.textContent).toContain('Could not sign in')
    expect(region.textContent).toContain('That did not work.')
    expect(region.querySelector('svg, [class*="i-"]')).not.toBeNull()
  })

  it('announces a notice politely', () => {
    const wrapper = mountAlert({ tone: 'caution' }, 'You are offline.')
    expect(wrapper.root.querySelector('[role="status"]')?.textContent).toContain('You are offline.')
    expect(wrapper.root.querySelector('[role="alert"]')).toBeNull()
  })

  it('announces a success politely and not by colour alone', () => {
    const wrapper = mountAlert({ tone: 'good', title: 'Saved' }, 'Google is linked.')
    const region = wrapper.root.querySelector('[role="status"]')!
    expect(region.textContent).toContain('Saved')
    expect(region.textContent).toContain('Google is linked.')
    expect(region.querySelector('svg, [class*="i-"]')).not.toBeNull()
    expect(wrapper.root.querySelector('[role="alert"]')).toBeNull()
  })

  it('is not interactive', () => {
    expect(mountAlert({}).root.querySelector('button, a, input, [tabindex]')).toBeNull()
  })
})
