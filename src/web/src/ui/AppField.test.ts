import { h, nextTick } from 'vue'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppField from './AppField.vue'

const field = (props: Record<string, unknown>) => mountApp(() => h(AppField, { label: 'Email', ...props }))

describe('AppField', () => {
  it('puts the test id on the input element and nowhere else', () => {
    const wrapper = field({ dataTestid: 'email-input' })
    const marked = wrapper.root.querySelectorAll('[data-testid="email-input"]')
    expect(marked).toHaveLength(1)
    expect(marked[0]?.tagName).toBe('INPUT')
  })

  it('accepts the test id as a plain data-testid attribute', () => {
    const wrapper = mountApp(() => h(AppField, { label: 'Email', 'data-testid': 'email-input' }))
    expect(wrapper.root.querySelector('input')?.getAttribute('data-testid')).toBe('email-input')
  })

  it('puts the attributes it is given on the input, not on the wrapper', () => {
    const wrapper = field({ inputAttrs: { 'data-hook': 'x' } })
    const marked = wrapper.root.querySelectorAll('[data-hook="x"]')
    expect(marked).toHaveLength(1)
    expect(marked[0]?.tagName).toBe('INPUT')
  })

  it('names the input by its visible label', () => {
    const wrapper = field({})
    const input = wrapper.root.querySelector('input')!
    const label = wrapper.root.querySelector('label')!
    expect(label.textContent).toContain('Email')
    expect(label.getAttribute('for')).toBe(input.id)
    expect(input.id).not.toBe('')
  })

  it('describes the input with its hint', () => {
    const wrapper = field({ hint: 'We never share it' })
    const input = wrapper.root.querySelector('input')!
    const describedBy = input.getAttribute('aria-describedby')!.split(' ')
    const texts = describedBy.map((id: string) => document.getElementById(id)?.textContent?.trim())
    expect(texts).toContain('We never share it')
  })

  it('marks the input invalid and describes it with the error message', () => {
    const wrapper = field({ error: 'Enter a valid email' })
    const input = wrapper.root.querySelector('input')!
    expect(input.getAttribute('aria-invalid')).toBe('true')
    const texts = input
      .getAttribute('aria-describedby')!
      .split(' ')
      .map((id: string) => document.getElementById(id)?.textContent?.trim())
    expect(texts).toContain('Enter a valid email')
  })

  it('is not invalid when there is no error', () => {
    const input = field({}).root.querySelector('input')!
    expect(input.getAttribute('aria-invalid')).not.toBe('true')
  })

  it('passes required, type and disabled to the input', () => {
    const input = field({ required: true, type: 'email', disabled: true }).element.querySelector('input')!
    expect(input.required).toBe(true)
    expect(input.type).toBe('email')
    expect(input.disabled).toBe(true)
  })

  it('passes autocomplete and name to the input so browsers can fill it', () => {
    const input = field({ autocomplete: 'email', name: 'email' }).root.querySelector('input')!
    expect(input.getAttribute('autocomplete')).toBe('email')
    expect(input.name).toBe('email')
  })

  it('emits v-model updates as the user types', async () => {
    const updates: string[] = []
    const wrapper = field({ modelValue: '', 'onUpdate:modelValue': (v: string) => updates.push(v) })
    const input = wrapper.root.querySelector('input')!
    input.value = 'a@b.c'
    input.dispatchEvent(new Event('input', { bubbles: true }))
    expect(updates).toEqual(['a@b.c'])
  })
})

describe('AppField read-only', () => {
  it('shows a value that can be selected but not edited', () => {
    const wrapper = mountApp(() => h(AppField, { label: 'Address', readonly: true, modelValue: 'https://example.test/x' }))
    const input = wrapper.root.querySelector('input')!
    expect(input.readOnly).toBe(true)
    expect(input.disabled).toBe(false)
    expect(input.value).toBe('https://example.test/x')
  })

  it('shows a suffix after the input without making it part of the value', () => {
    const wrapper = field({ suffix: 'g' })
    expect(wrapper.root.querySelector('[data-field-suffix]')?.textContent).toBe('g')
    expect(wrapper.root.querySelector('input')?.value).toBe('')
  })

  it('shows no suffix by default', () => {
    expect(field({}).root.querySelector('[data-field-suffix]')).toBeNull()
  })
})

describe('AppField for a password', () => {
  const button = (wrapper: ReturnType<typeof field>) => wrapper.root.querySelector<HTMLButtonElement>('button')!

  it('shows and hides what was typed with a button that never submits', async () => {
    const wrapper = field({ label: 'Password', type: 'password', modelValue: 'correct horse' })
    const input = wrapper.root.querySelector('input')!
    expect(button(wrapper).getAttribute('aria-label')).toBe('Show password')
    expect(button(wrapper).type).toBe('button')
    expect(input.type).toBe('password')

    button(wrapper).focus()
    button(wrapper).click()
    await nextTick()
    expect(input.type).toBe('text')
    expect(input.value).toBe('correct horse')
    expect(button(wrapper).getAttribute('aria-label')).toBe('Hide password')
    expect(document.activeElement).toBe(button(wrapper))

    button(wrapper).click()
    await nextTick()
    expect(input.type).toBe('password')
  })

  it('has no such button on any other field', () => {
    expect(field({ type: 'email' }).root.querySelector('button')).toBeNull()
  })
})
