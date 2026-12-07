import { defineComponent, h, type VNodeChild } from 'vue'
import { mount } from '@vue/test-utils'
import AppRoot from '@/ui/AppRoot.vue'
import { uiPlugin } from '@/ui/plugin'

export function mountApp(render: () => VNodeChild) {
  const Host = defineComponent({
    setup: () => () => h(AppRoot, null, { default: render }),
  })
  const wrapper = mount(Host, { attachTo: document.body, global: { plugins: [uiPlugin] } })
  return Object.assign(wrapper, { root: wrapper.element as HTMLElement })
}
