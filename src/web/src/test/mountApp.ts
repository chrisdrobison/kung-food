import { defineComponent, h, type Plugin, type VNodeChild } from 'vue'
import { mount } from '@vue/test-utils'
import AppRoot from '@/ui/AppRoot.vue'
import { uiPlugin } from '@/ui/plugin'

export function mountApp(render: () => VNodeChild, options: { plugins?: Plugin[] } = {}) {
  const Host = defineComponent({
    setup: () => () => h(AppRoot, null, { default: render }),
  })
  const wrapper = mount(Host, {
    attachTo: document.body,
    global: { plugins: [uiPlugin, ...(options.plugins ?? [])] },
  })
  return Object.assign(wrapper, { root: wrapper.element as HTMLElement })
}
