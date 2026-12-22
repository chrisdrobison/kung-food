import { onBeforeUnmount, onMounted, ref, type Ref } from 'vue'

/** Tracks the width of an element's own box. */
export function useContainerWidth(target: Ref<HTMLElement | null>) {
  const width = ref<number | null>(null)
  let observer: ResizeObserver | undefined

  onMounted(() => {
    const el = target.value
    if (!el) return
    width.value = el.getBoundingClientRect().width
    observer = new ResizeObserver((entries) => {
      const entry = entries[entries.length - 1]
      if (entry) width.value = entry.contentRect.width
    })
    observer.observe(el)
  })
  onBeforeUnmount(() => observer?.disconnect())

  return width
}
