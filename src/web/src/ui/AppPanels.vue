<script setup lang="ts">
import { computed, ref } from 'vue'
import AppTabs from './AppTabs.vue'
import { useContainerWidth } from './useContainerWidth'

type Panel = {
  value: string
  label: string
  columnLabel?: string
  /** Kept in view beside the rest while the page scrolls, and scrolling by itself when taller than the window. */
  sticky?: boolean
  /** Wide, shown under this panel's content in its column instead of in a column of its own. */
  under?: string
}

const props = withDefaults(defineProps<{ panels: Panel[]; minWidth?: number; columns?: string }>(), { minWidth: 900 })

const root = ref<HTMLElement | null>(null)
const width = useContainerWidth(root)
const wide = computed(() => width.value !== null && width.value >= props.minWidth)
const selected = ref(props.panels[0]?.value)
const uid = Math.random().toString(36).slice(2, 8)

const columnPanels = computed(() => props.panels.filter((panel) => !panel.under))
const underOf = (value: string) => props.panels.filter((panel) => panel.under === value)
const template = computed(() => props.columns ?? `repeat(${columnPanels.value.length}, minmax(0, 1fr))`)
</script>

<template>
  <div ref="root" class="w-full">
    <template v-if="width !== null">
      <div v-if="wide" class="grid items-start gap-6" :style="{ gridTemplateColumns: template }">
        <section
          v-for="panel in columnPanels"
          :key="panel.value"
          :data-panel="panel.value"
          :aria-labelledby="`${uid}-${panel.value}`"
          class="min-w-0"
          :class="panel.sticky ? 'sticky top-4 -mx-2 max-h-[calc(100dvh-2rem)] overflow-y-auto px-2' : ''"
        >
          <h2 :id="`${uid}-${panel.value}`" class="mb-3 text-lg font-semibold">{{ panel.columnLabel ?? panel.label }}</h2>
          <slot :name="panel.value" :wide="true" />
          <section v-for="inner in underOf(panel.value)" :key="inner.value" :aria-labelledby="`${uid}-${inner.value}`" class="mt-8">
            <h2 :id="`${uid}-${inner.value}`" class="mb-3 text-lg font-semibold">{{ inner.columnLabel ?? inner.label }}</h2>
            <slot :name="inner.value" :wide="true" />
          </section>
        </section>
      </div>
      <AppTabs v-else v-model="selected" :items="panels.map(({ value, label }) => ({ value, label }))">
        <template #default="{ item }">
          <div class="pt-4"><slot :name="item.value" :wide="false" /></div>
        </template>
      </AppTabs>
    </template>
  </div>
</template>
