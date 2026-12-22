<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import type { PantryUseRowDetail, StockState } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import AppStateButton from '@/ui/AppStateButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { amountHelp } from './pantryAmount'
import { buildUndoStockUpdate, chooseState, formatDetailLine, doesRowDiffer, buildStockUpdate, showsField, startDraft, getUnitLabel, isUnreadable, type PantryUseDraft } from './pantryUse'
import { usePantry } from './usePantry'

const props = defineProps<{ rows: PantryUseRowDetail[]; portal?: string }>()
const emit = defineEmits<{ close: [] }>()

const states: { state: StockState; tone: 'neutral' | 'caution' | 'bad' }[] = [
  { state: 'Have', tone: 'neutral' },
  { state: 'Low', tone: 'caution' },
  { state: 'Out', tone: 'bad' },
]

const pantry = usePantry()
const drafts = ref<PantryUseDraft[]>(props.rows.map(startDraft))
const unread = ref<string[]>([])
const phase = ref<'ask' | 'done'>('ask')
const sent = ref<PantryUseDraft[]>([])
const working = ref(false)
const failed = ref<string | null>(null)
useErrorToast(failed)
const root = ref<HTMLElement | null>(null)

const anyDiffers = computed(() => drafts.value.some(doesRowDiffer))

/** Focuses the sheet so a screen reader reads its name and contents. */
async function announce() {
  await nextTick()
  const sheet = root.value?.closest<HTMLElement>('[role="dialog"]')
  if (!sheet) return
  sheet.tabIndex = -1
  sheet.focus()
}

onMounted(announce)

function choose(index: number, state: StockState) {
  drafts.value[index] = chooseState(drafts.value[index]!, state)
  unread.value = unread.value.filter((id) => id !== drafts.value[index]!.row.stockId)
}

function buildStateMenuItems(index: number): MenuItem[] {
  const draft = drafts.value[index]!
  return states.map(({ state }) => ({
    label: state,
    checked: draft.state === state,
    disabled: working.value,
    onSelect: () => choose(index, state),
  }))
}

const getStateTone = (state: StockState) => states.find((entry) => entry.state === state)?.tone ?? 'neutral'

async function send(entries: ReturnType<typeof buildStockUpdate>[]) {
  failed.value = null
  working.value = true
  const kept = await pantry.setStocks(entries)
  working.value = false
  if (!kept) failed.value = pantry.problem.value
  return kept
}

async function update() {
  if (working.value) return
  const bad = drafts.value.filter(isUnreadable)
  unread.value = bad.map((draft) => draft.row.stockId)
  if (bad.length > 0) return
  const changed = drafts.value.filter(doesRowDiffer)
  if (changed.length === 0 || !(await send(changed.map(buildStockUpdate)))) return
  sent.value = changed
  phase.value = 'done'
  void announce()
}

async function undo() {
  if (working.value || !(await send(sent.value.map((draft) => buildUndoStockUpdate(draft.row))))) return
  phase.value = 'ask'
  void announce()
}
</script>

<template>
  <div ref="root" class="space-y-4" data-pantry-use-step :data-phase="phase">
    <p role="status" aria-live="polite" :class="phase === 'done' ? 'font-medium' : 'sr-only'" data-pantry-use-status>{{ phase === 'done' ? 'Pantry updated.' : '' }}</p>
    <template v-if="phase === 'ask'">
      <ul class="divide-y divide-line">
        <li v-for="(draft, index) in drafts" :key="draft.row.stockId" class="py-2" data-pantry-use-row :data-stock-id="draft.row.stockId" :data-state="draft.state">
          <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
            <div class="min-w-36 flex-1">
              <span class="block text-sm font-medium [overflow-wrap:anywhere] pointer-coarse:text-base" data-pantry-use-name>{{ draft.row.name }}</span>
              <span class="block text-xs text-ink-muted [overflow-wrap:anywhere] pointer-coarse:text-sm" data-pantry-use-detail>{{ formatDetailLine(draft.row) }}</span>
            </div>
            <div class="ml-auto flex shrink-0 items-center gap-2">
              <template v-if="showsField(draft)">
                <div class="w-24">
                  <AppField
                    v-model="draft.text"
                    :label="`Left of ${draft.row.name.toLowerCase()}`"
                    hide-label
                    name="pantry-use-left"
                    inputmode="decimal"
                    autocomplete="off"
                    @update:model-value="unread = unread.filter((id) => id !== draft.row.stockId)"
                  />
                </div>
                <span v-if="getUnitLabel(draft.row)" class="text-sm text-ink-muted" data-pantry-use-unit>{{ getUnitLabel(draft.row) }}</span>
              </template>
              <AppMenu :label="`${draft.row.name}: ${draft.state}`" :items="buildStateMenuItems(index)" :portal="portal">
                <template #trigger>
                  <AppStateButton :label="draft.state" :name="`${draft.row.name}: ${draft.state}`" :tone="getStateTone(draft.state)" :disabled="working" data-pantry-use-state />
                </template>
              </AppMenu>
            </div>
          </div>
          <p v-if="unread.includes(draft.row.stockId)" class="mt-1 text-error" role="alert" data-pantry-use-problem>{{ amountHelp }}</p>
        </li>
      </ul>
      <div class="flex flex-wrap justify-end gap-3">
        <AppButton variant="secondary" label="Skip" :disabled="working" data-pantry-use-skip @click="emit('close')" />
        <AppButton label="Update pantry" :disabled="!anyDiffers" :loading="working" data-pantry-use-update @click="update" />
      </div>
    </template>
    <template v-else>
      <div class="flex flex-wrap justify-end gap-3">
        <AppButton variant="secondary" label="Undo" :loading="working" data-pantry-use-undo @click="undo" />
        <AppButton label="Done" :disabled="working" data-pantry-use-done @click="emit('close')" />
      </div>
    </template>
  </div>
</template>
