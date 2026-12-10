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
  }>(),
  { layout: 'inline' },
)

const route = useRoute()
const router = useRouter()
const current = computed(() =>
  [router.resolve(props.to).path, ...(props.alsoUnder ?? [])].some((base) => route.path === base || route.path.startsWith(`${base}/`)),
)
</script>

<template>
  <RouterLink v-slot="{ href, navigate }" :to="to" custom>
    <a
      :href="href"
      :aria-current="current ? 'page' : undefined"
      :aria-label="accessibleName"
      class="relative flex min-h-11 min-w-11 items-center rounded-lg text-ink-muted no-underline hover:bg-sunken hover:text-ink"
      :class="[
        layout === 'stacked' ? 'flex-col justify-center gap-0.5 px-2 py-1.5 text-xs' : 'gap-3 px-3 py-2 text-base',
        current ? 'bg-sunken font-semibold text-ink' : 'font-medium',
      ]"
      @click="navigate"
    >
      <span
        v-if="current"
        aria-hidden="true"
        class="absolute rounded-full bg-highlight"
        :class="layout === 'stacked' ? 'inset-x-4 top-0 h-1' : 'inset-y-2 left-0 w-1'"
      />
      <slot name="icon"><AppIcon v-if="icon" :name="icon" class="size-6 shrink-0" /></slot>
      <span class="min-w-0 truncate">{{ label }}</span>
    </a>
  </RouterLink>
</template>
