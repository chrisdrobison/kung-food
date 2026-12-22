import { ref, shallowRef } from 'vue'
import type { MenuListItem } from '@/api'
import { failureOf, loadMenus } from './menuSource'

/** The household's menus, read from the server every time. */
export function useMenuList() {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<MenuListItem[] | null>(null)
  const failure = ref<ReturnType<typeof failureOf> | null>(null)

  async function load() {
    status.value = 'loading'
    try {
      data.value = await loadMenus()
      status.value = 'ready'
    } catch (error) {
      failure.value = failureOf(error)
      status.value = 'failed'
    }
  }

  void load()
  return { status, data, failure, retry: load }
}
