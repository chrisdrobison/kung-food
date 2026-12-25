import { onBeforeUnmount, ref, shallowRef } from 'vue'
import type { MenuListItem } from '@/api'
import { toFailure, loadMenus } from './menuSource'

/** Reads the list on screen again, when there is one. */
let refreshShown: (() => Promise<void>) | null = null
export const refreshMenuList = () => refreshShown?.() ?? Promise.resolve()

/** The household's menus, read from the server every time. */
export function useMenuList() {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<MenuListItem[] | null>(null)
  const failure = ref<ReturnType<typeof toFailure> | null>(null)

  async function load() {
    status.value = 'loading'
    try {
      data.value = await loadMenus()
      status.value = 'ready'
    } catch (error) {
      failure.value = toFailure(error)
      status.value = 'failed'
    }
  }

  /** Reads again behind what is shown, which stays when that fails. */
  const refresh = () =>
    loadMenus().then(
      (menus) => void (data.value = menus),
      () => undefined,
    )
  refreshShown = refresh
  onBeforeUnmount(() => {
    if (refreshShown === refresh) refreshShown = null
  })

  void load()
  return { status, data, failure, retry: load }
}
