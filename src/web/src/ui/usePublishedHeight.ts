import { onBeforeUnmount, shallowRef, watch, type Ref } from 'vue'
import { usePublishedRootProperty } from './usePublishedRootProperty'

/** Publishes the height of an element on the root element, as a CSS custom property, while the element is there. */
export function usePublishedHeight(name: string, element: Ref<HTMLElement | null>) {
  const height = shallowRef<string | null>(null)
  usePublishedRootProperty(name, height)
  const observer = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(() => measure())

  function measure() {
    const pixels = element.value?.offsetHeight ?? 0
    height.value = pixels > 0 ? `${pixels}px` : null
  }

  watch(element, (now) => {
    observer?.disconnect()
    if (now) observer?.observe(now)
    measure()
  })
  onBeforeUnmount(() => observer?.disconnect())
}
