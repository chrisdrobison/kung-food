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
  /** Shown as a tab beside this panel in its column on a wide screen. */
  tab?: string
}

const props = withDefaults(defineProps<{ panels: Panel[]; minWidth?: number; columns?: string }>(), { minWidth: 900 })

const root = ref<HTMLElement | null>(null)
const width = useContainerWidth(root)
const wide = computed(() => width.value !== null && width.value >= props.minWidth)
const selected = ref(props.panels[0]?.value)
const uid = Math.random().toString(36).slice(2, 8)

const columnPanels = computed(() => props.panels.filter((panel) => !panel.under && !panel.tab))
const listPanelsUnder = (value: string) => props.panels.filter((panel) => panel.under === value)
const listTabsOf = (value: string) => props.panels.filter((panel) => panel.tab === value)
const buildColumnTabs = (panel: Panel) => [panel, ...listTabsOf(panel.value)].map(({ value, label }) => ({ value, label }))
const columnSelected = ref<Record<string, string>>({})
const template = computed(() => props.columns ?? `repeat(${columnPanels.value.length}, minmax(0, 1fr))`)
</script>

<template>
  <div ref="root" class="w-full">
    <template v-if="width !== null">
      <div v-if="wide" class="grid items-start gap-x-10 gap-y-6" :style="{ gridTemplateColumns: template }">
        <section
          v-for="panel in columnPanels"
          :key="panel.value"
          :data-panel="panel.value"
          :aria-labelledby="listTabsOf(panel.value).length > 0 ? undefined : `${uid}-${panel.value}`"
          :aria-label="listTabsOf(panel.value).length > 0 ? panel.label : undefined"
          class="min-w-0"
          :class="panel.sticky ? 'sticky top-4 -mx-2 max-h-[calc(100dvh-2rem)] overflow-y-auto px-2' : ''"
        >
          <template v-if="listTabsOf(panel.value).length > 0">
            <AppTabs
              :model-value="columnSelected[panel.value] ?? panel.value"
              :items="buildColumnTabs(panel)"
              @update:model-value="columnSelected[panel.value] = $event as string"
            >
              <template #default="{ item }">
                <div class="pt-4">
                  <template v-if="item.value === panel.value">
                    <slot :name="panel.value" />
                    <section v-for="inner in listPanelsUnder(panel.value)" :key="inner.value" :aria-labelledby="`${uid}-${inner.value}`" class="mt-8">
                      <h2 :id="`${uid}-${inner.value}`" class="mb-3 text-lg font-semibold">{{ inner.columnLabel ?? inner.label }}</h2>
                      <slot :name="inner.value" />
                    </section>
                  </template>
                  <slot v-else :name="item.value" />
                </div>
              </template>
            </AppTabs>
          </template>
          <template v-else>
            <h2 :id="`${uid}-${panel.value}`" class="mb-3 text-lg font-semibold">{{ panel.columnLabel ?? panel.label }}</h2>
            <slot :name="panel.value" />
            <section v-for="inner in listPanelsUnder(panel.value)" :key="inner.value" :aria-labelledby="`${uid}-${inner.value}`" class="mt-8">
              <h2 :id="`${uid}-${inner.value}`" class="mb-3 text-lg font-semibold">{{ inner.columnLabel ?? inner.label }}</h2>
              <slot :name="inner.value" />
            </section>
          </template>
        </section>
      </div>
      <AppTabs v-else v-model="selected" :items="panels.map(({ value, label }) => ({ value, label }))">
        <template #default="{ item }">
          <div class="pt-4"><slot :name="item.value" /></div>
        </template>
      </AppTabs>
    </template>
  </div>
</template>
