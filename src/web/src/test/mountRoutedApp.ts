import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import { api } from '@/api'
import AppShell from '@/layout/AppShell.vue'
import { installSessionGuard } from '@/features/session/sessionGuard'
import { routes } from '@/router'
import { makeProblemResponse } from './authFakes'
import { mountApp } from './mountApp'

type Answer = (request: Request) => Response | Promise<Response>

/** Mounts the real routes and guard with the API answering from a "METHOD /path" table. */
export async function mountRoutedApp(path: string, answers: Record<string, Answer> = {}, shell = false) {
  const table: Record<string, Answer> = {
    'GET /api/auth/me': () => makeProblemResponse(401, 'unauthorised', 'Sign in.'),
    ...answers,
  }
  const requests: Request[] = []
  const fetchStub = (async (input: Request) => {
    requests.push(input.clone())
    const answer = table[`${input.method} ${new URL(input.url).pathname}`]
    if (!answer) throw new TypeError('Failed to fetch')
    return answer(input)
  }) as unknown as typeof fetch
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })

  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createRouter({ history: createMemoryHistory(), routes })
  const stop = installSessionGuard(router)
  await router.push(path)
  const wrapper = mountApp(() => h(shell ? AppShell : RouterView), { plugins: [pinia, router] })
  await flushPromises()

  const root = wrapper.root
  return {
    wrapper,
    root,
    router,
    requests,
    stop,
    unmount: () => wrapper.unmount(),
    settle: flushPromises,
    button: (label: string) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.includes(label) || b.getAttribute('aria-label') === label) as HTMLButtonElement,
    input: (label: string) => {
      const field = [...root.querySelectorAll('label')].find((l) => l.textContent?.includes(label))
      return root.querySelector<HTMLInputElement>(`#${field?.getAttribute('for')}`)!
    },
    type(input: HTMLInputElement, value: string) {
      input.value = value
      input.dispatchEvent(new Event('input', { bubbles: true }))
    },
    where: () => router.currentRoute.value,
  }
}
