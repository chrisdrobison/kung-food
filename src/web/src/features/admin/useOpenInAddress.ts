import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'

/** Which row's panel is open, kept as `open` in the address, so Back closes it and a link opens it. */
export function useOpenInAddress() {
  const route = useRoute()
  const router = useRouter()
  const openId = computed(() => (typeof route.query.open === 'string' ? route.query.open.toLowerCase() : ''))

  function openPanel(id: string) {
    if (id !== openId.value) void router.push({ query: { ...route.query, open: id } })
  }

  function closePanel() {
    if (openId.value) void router.replace({ query: { ...route.query, open: undefined } })
  }

  return { openId, openPanel, closePanel }
}
