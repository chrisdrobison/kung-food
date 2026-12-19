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
  }>(),
  { layout: 'inline' },
)

const badgeText = computed(() => ((props.badge ?? 0) <= 0 ? '' : (props.badge as number) > 99 ? '99+' : String(props.badge)))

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
      class="relative flex items-center rounded-lg no-underline"
      :class="[
        layout === 'stacked'
          ? 'min-h-11 min-w-11 flex-col justify-center gap-0.5 px-2 py-1.5 text-xs'
          : 'min-h-(--kf-target) min-w-(--kf-target) gap-3 px-3 py-1 text-base',
        current ? 'bg-accent-soft font-semibold text-accent-soft-ink' : 'font-medium text-ink-muted hover:bg-sunken hover:text-ink',
      ]"
      @click="navigate"
    >
      <slot name="icon"><AppIcon v-if="icon" :name="icon" class="size-6 shrink-0" /></slot>
      <span class="min-w-0 truncate">{{ label }}</span>
      <span
        v-if="badgeText"
        aria-hidden="true"
        class="rounded-full bg-ink px-1.5 text-xs leading-5 font-semibold text-surface tabular-nums"
        :class="layout === 'stacked' ? 'absolute top-0.5 left-1/2 ml-1' : 'ml-auto'"
        data-nav-badge
      >
        {{ badgeText }}
      </span>
    </a>
  </RouterLink>
</template>
