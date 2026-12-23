import { onBeforeUnmount, toValue, watch, type MaybeRefOrGetter } from 'vue'

const publishers = new Map<string, Map<symbol, string>>()

/** Sets a CSS custom property on the root element while anything publishes it; the newest value wins. */
export function usePublishedRootProperty(name: string, value: MaybeRefOrGetter<string | null>) {
  const publisher = Symbol()

  function publish(next: string | null) {
    const values = publishers.get(name) ?? new Map<symbol, string>()
    publishers.set(name, values)
    const published = values.delete(publisher)
    if (next !== null) values.set(publisher, next)
    else if (!published) return

    const newest = [...values.values()].at(-1)
    if (newest === undefined) document.documentElement.style.removeProperty(name)
    else document.documentElement.style.setProperty(name, newest)
  }

  watch(() => toValue(value), publish, { immediate: true })
  onBeforeUnmount(() => publish(null))
}
