import { inject, type InjectionKey, type Ref } from 'vue'

export interface PanelFootContext {
  target: Ref<HTMLElement | null>
  close: () => void
}

export const panelFootKey: InjectionKey<PanelFootContext> = Symbol('panel-foot')

/** The foot of the page's side panel and the way to close it. */
export function usePanelFoot() {
  const context = inject(panelFootKey)
  if (!context) throw new Error('There is no side panel to stand in.')
  return context
}
