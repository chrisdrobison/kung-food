import { defineComponent, h, type Plugin, type VNodeChild } from 'vue'
import { mount } from '@vue/test-utils'
import AppRoot from '@/ui/AppRoot.vue'
import { uiPlugin } from '@/ui/plugin'
import { useAppToast } from '@/ui/useAppToast'

export function mountApp(render: () => VNodeChild, options: { plugins?: Plugin[] } = {}) {
  const Host = defineComponent({
    setup() {
      // Toasts are kept for the whole page, so a test starts with none left by the one before.
      useAppToast().clear()
      return () => h(AppRoot, null, { default: render })
    },
  })
  const wrapper = mount(Host, {
    attachTo: document.body,
    global: { plugins: [uiPlugin, ...(options.plugins ?? [])] },
  })
  return Object.assign(wrapper, { root: wrapper.element as HTMLElement })
}
