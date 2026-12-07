import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppNavItem from './AppNavItem.vue'

async function mountItem(path: string) {
  const Page = { render: () => null }
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', component: Page },
      { path: '/plan', component: Page },
      { path: '/plan/week', component: Page },
      { path: '/pantry', component: Page },
    ],
  })
  await router.push(path)
  const wrapper = mountApp(() => h(AppNavItem, { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' }), {
    plugins: [router],
  })
  await flushPromises()
  return { router, link: wrapper.root.querySelector('a')! }
}

describe('AppNavItem', () => {
  it('is a link named by its label that goes to its destination', async () => {
    const { link } = await mountItem('/')
    expect(link.textContent?.trim()).toBe('Plan')
    expect(link.getAttribute('href')).toBe('/plan')
  })

  it('is marked as the current page on its destination', async () => {
    const { link } = await mountItem('/plan')
    expect(link.getAttribute('aria-current')).toBe('page')
  })

  it('stays marked on a page inside its destination', async () => {
    const { link } = await mountItem('/plan/week')
    expect(link.getAttribute('aria-current')).toBe('page')
  })

  it('is not marked on another destination', async () => {
    const { link } = await mountItem('/pantry')
    expect(link.hasAttribute('aria-current')).toBe(false)
  })

  it('goes to its destination when activated', async () => {
    const { link, router } = await mountItem('/pantry')
    link.click()
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/plan')
  })

  it('is reachable by keyboard focus', async () => {
    const { link } = await mountItem('/')
    link.focus()
    expect(document.activeElement).toBe(link)
  })
})
