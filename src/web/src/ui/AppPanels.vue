<script setup lang="ts">
import { computed, ref } from 'vue'
import AppTabs from './AppTabs.vue'
import { useContainerWidth } from './useContainerWidth'

type Panel = { value: string; label: string; columnLabel?: string }

const props = withDefaults(defineProps<{ panels: Panel[]; minWidth?: number }>(), { minWidth: 900 })

const root = ref<HTMLElement | null>(null)
const width = useContainerWidth(root)
const wide = computed(() => width.value !== null && width.value >= props.minWidth)
const selected = ref(props.panels[0]?.value)
const uid = Math.random().toString(36).slice(2, 8)
</script>

<template>
  <div ref="root" class="w-full">
    <template v-if="width !== null">
      <div v-if="wide" class="grid items-start gap-6" :style="{ gridTemplateColumns: `repeat(${panels.length}, minmax(0, 1fr))` }">
        <section v-for="panel in panels" :key="panel.value" :aria-labelledby="`${uid}-${panel.value}`" class="min-w-0">
          <h2 :id="`${uid}-${panel.value}`" class="mb-3 text-lg font-semibold">{{ panel.columnLabel ?? panel.label }}</h2>
          <slot :name="panel.value" />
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
