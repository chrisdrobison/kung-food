<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, useRoute, useRouter, type RouteLocationRaw } from 'vue-router'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const props = withDefaults(
  defineProps<{
    label: string
    to: RouteLocationRaw
    icon?: AppIconName
    accessibleName?: string
    layout?: 'stacked' | 'inline'
    alsoUnder?: string[]
    /** Current only at this path, not below it. */
    exact?: boolean
    /** A count shown on the item: nothing at 0 and "99+" above 99. Give `accessibleName` with it, since the badge itself is hidden from assistive technology. */
    badge?: number
    /** A plain number of what waits at the destination, such as items to buy, where `badge` is a pill for news. Hidden and capped alike. */
    count?: number
  }>(),
  { layout: 'inline' },
)

const formatTally = (tally = 0) => (tally <= 0 ? '' : tally > 99 ? '99+' : String(tally))
const badgeText = computed(() => formatTally(props.badge))
const countText = computed(() => formatTally(props.count))

const route = useRoute()
const router = useRouter()
const current = computed(() =>
  [router.resolve(props.to).path, ...(props.alsoUnder ?? [])].some(
    (base) => route.path === base || (!props.exact && route.path.startsWith(`${base}/`)),
  ),
)
</script>

<template>
  <RouterLink v-slot="{ href, navigate }" :to="to" custom>
    <a
      :href="href"
      :aria-current="current ? 'page' : undefined"
      :aria-label="accessibleName"
      class="relative flex items-center no-underline"
      :class="[
        layout === 'stacked'
          ? 'min-h-13 min-w-11 flex-col justify-center gap-1 rounded-xl px-1 py-1.5 text-xs font-semibold'
          : 'min-h-(--kf-target) min-w-(--kf-target) gap-3 rounded-[0.625rem] px-3 py-1 text-[0.9375rem]',
        current
          ? 'bg-bar-current font-semibold text-bar-current-ink'
          : ['text-bar-ink hover:bg-white/10', layout === 'inline' ? 'font-medium' : ''],
      ]"
      @click="navigate"
    >
      <slot name="icon"><AppIcon v-if="icon" :name="icon" :class="['shrink-0', layout === 'stacked' ? 'size-5.5' : 'size-5']" /></slot>
      <span class="max-w-full min-w-0 truncate">{{ label }}</span>
      <span
        v-if="badgeText"
        aria-hidden="true"
        class="rounded-full bg-mark px-1.5 text-xs leading-5 font-semibold text-mark-ink tabular-nums"
        :class="layout === 'stacked' ? 'absolute top-0.5 left-1/2 ml-1' : 'ml-auto'"
        data-nav-badge
      >
        {{ badgeText }}
      </span>
      <span v-if="countText" aria-hidden="true" class="ml-auto text-[0.8125rem] font-semibold tabular-nums" data-nav-count>{{ countText }}</span>
    </a>
  </RouterLink>
</template>
