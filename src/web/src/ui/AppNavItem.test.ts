import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppNavItem from './AppNavItem.vue'

async function mountItem(path: string, extra: Record<string, unknown> = {}) {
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
  const wrapper = mountApp(() => h(AppNavItem, { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days', ...extra }), {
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

  it('shows no badge at 0 or without one', async () => {
    expect((await mountItem('/', { badge: 0 })).link.querySelector('[data-nav-badge]')).toBeNull()
    expect((await mountItem('/')).link.querySelector('[data-nav-badge]')).toBeNull()
  })

  it('shows the count as a badge that assistive technology skips, so the name carries the count', async () => {
    const { link } = await mountItem('/', { badge: 3, accessibleName: 'Plan, 3 new' })
    const badge = link.querySelector('[data-nav-badge]')!
    expect(badge.textContent?.trim()).toBe('3')
    expect(badge.getAttribute('aria-hidden')).toBe('true')
    expect(link.getAttribute('aria-label')).toBe('Plan, 3 new')
  })

  it('shows 99 as it is and anything above as 99+', async () => {
    expect((await mountItem('/', { badge: 99 })).link.querySelector('[data-nav-badge]')?.textContent?.trim()).toBe('99')
    expect((await mountItem('/', { badge: 100 })).link.querySelector('[data-nav-badge]')?.textContent?.trim()).toBe('99+')
  })

  it('shows a count as a plain number that assistive technology skips, hidden at 0 and capped at 99+', async () => {
    const { link } = await mountItem('/', { count: 2, accessibleName: 'Plan, 2 to buy' })
    const count = link.querySelector('[data-nav-count]')!
    expect(count.textContent?.trim()).toBe('2')
    expect(count.getAttribute('aria-hidden')).toBe('true')
    expect(link.getAttribute('aria-label')).toBe('Plan, 2 to buy')
    expect(link.querySelector('[data-nav-badge]')).toBeNull()
    expect((await mountItem('/', { count: 0 })).link.querySelector('[data-nav-count]')).toBeNull()
    expect((await mountItem('/', { count: 100 })).link.querySelector('[data-nav-count]')?.textContent?.trim()).toBe('99+')
  })
})
