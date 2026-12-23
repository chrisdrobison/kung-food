import { onBeforeUnmount, toValue, watch, type MaybeRefOrGetter } from 'vue'

/** Sets a CSS custom property on the root element while there is a value, and removes what it set on unmount. */
export function usePublishedRootProperty(name: string, value: MaybeRefOrGetter<string | null>) {
  let published = false

  function publish(next: string | null) {
    if (next !== null) document.documentElement.style.setProperty(name, next)
    else if (published) document.documentElement.style.removeProperty(name)
    published = next !== null
  }

  watch(() => toValue(value), publish, { immediate: true })
  onBeforeUnmount(() => publish(null))
}
