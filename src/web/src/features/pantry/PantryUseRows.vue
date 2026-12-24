<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import type { StockState } from '@/api'
import AppField from '@/ui/AppField.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import { amountHelp } from './pantryAmount'
import { formatDetailLine, getUnitLabel, showsField } from './pantryUse'
import type { PantryUseForm } from './usePantryUse'

defineProps<{ form: PantryUseForm }>()

const states = (['Have', 'Low', 'Out'] as const).map((state) => ({ label: state, value: state }))
const root = ref<HTMLElement | null>(null)

/** Focuses the panel, when the rows are in one, so a screen reader reads its new name and contents. */
async function announceInPanel() {
  await nextTick()
  const panel = root.value?.closest<HTMLElement>('[role="dialog"]')
  if (!panel) return
  panel.tabIndex = -1
  panel.focus()
}

onMounted(announceInPanel)
</script>

<template>
  <ul ref="root" class="divide-y divide-line border-t border-line" data-pantry-use-step>
    <li v-for="(draft, index) in form.drafts" :key="draft.row.stockId" class="py-2" data-pantry-use-row :data-stock-id="draft.row.stockId" :data-state="draft.state">
      <div class="flex flex-wrap items-center justify-end gap-x-3 gap-y-1">
        <div class="min-w-32 flex-1">
          <span class="block font-semibold [overflow-wrap:anywhere]" data-pantry-use-name>{{ draft.row.name }}</span>
          <span class="block text-sm text-ink-muted [overflow-wrap:anywhere]" data-pantry-use-detail>{{ formatDetailLine(draft.row) }}</span>
        </div>
        <div v-if="showsField(draft)" class="flex shrink-0 items-center gap-2">
          <div class="w-24">
            <AppField
              v-model="draft.text"
              :label="`Left of ${draft.row.name.toLowerCase()}`"
              hide-label
              name="pantry-use-left"
              inputmode="decimal"
              autocomplete="off"
              @update:model-value="form.forgetUnread(draft.row.stockId)"
            />
          </div>
          <span v-if="getUnitLabel(draft.row)" class="text-sm text-ink-muted" data-pantry-use-unit>{{ getUnitLabel(draft.row) }}</span>
        </div>
        <AppSegmentedControl class="w-max shrink-0" :model-value="draft.state" :label="draft.row.name" :options="states" @update:model-value="form.choose(index, $event as StockState)" />
      </div>
      <p v-if="form.unread.includes(draft.row.stockId)" class="mt-1 text-error" role="alert" data-pantry-use-problem>{{ amountHelp }}</p>
    </li>
  </ul>
</template>
