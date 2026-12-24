<script setup lang="ts">
import { computed, nextTick, ref, useId, watch } from 'vue'
import type { CookLogEntryDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import PantryUseButtons from '@/features/pantry/PantryUseButtons.vue'
import PantryUseRows from '@/features/pantry/PantryUseRows.vue'
import { usePantryUse } from '@/features/pantry/usePantryUse'
import type { RecipeYield } from '@/features/recipe/recipeModel'
import { useVerdictTones } from '@/features/recipe/useVerdictTones'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import CookHistoryEntry from './CookHistoryEntry.vue'
import { formatDateInWords } from './cookLog'
import CookLogFields from './CookLogFields.vue'
import CookLogFoot from './CookLogFoot.vue'
import { getFailureMessage, removeCookLogEntry } from './cookLogSource'
import { useCookLog } from './useCookLog'
import { useCookLogForm } from './useCookLogForm'

const props = defineProps<{ recipeId: string; recipeTitle: string; recipeYield?: RecipeYield; scale: string; offline?: boolean }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const { entries, failure, loadEntries, refreshAfterChange } = useCookLog(props.recipeId)
const readTone = useVerdictTones(props.recipeId, () => (entries.value ?? []).flatMap((entry) => entry.verdicts.map((verdict) => verdict.eaterId)))

const open = ref(false)
const view = ref<'history' | 'form' | 'left'>('history')
/** Whether the form was reached from the history, and so goes back to it. */
const fromHistory = ref(true)
const editing = ref<CookLogEntryDetail>()
const left = usePantryUse()
const form = useCookLogForm(() => ({ recipeId: props.recipeId, scale: props.scale, entry: editing.value }))
const formId = useId()
const body = ref<HTMLElement | null>(null)

const removing = ref<CookLogEntryDetail | null>(null)
const removeOpen = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)

const findPanel = () => body.value?.closest<HTMLElement>('[role="dialog"]')
const findAddButton = () => findPanel()?.querySelector<HTMLElement>('[data-cook-log-add]')
const findEntryMenu = (entryId: string) => body.value?.querySelector<HTMLElement>(`[data-entry-id="${entryId}"] [data-cook-log-menu]`)

function showHistory() {
  view.value = 'history'
  fromHistory.value = true
  open.value = true
  if (!blocked.value) void loadEntries()
}

async function startForm(entry?: CookLogEntryDetail) {
  editing.value = entry
  view.value = 'form'
  void form.prepare()
  await nextTick()
  body.value?.querySelector<HTMLElement>('input')?.focus()
}

function showForm() {
  fromHistory.value = false
  open.value = true
  void startForm()
}

async function leaveForm() {
  if (!fromHistory.value) {
    open.value = false
    return
  }
  const back = editing.value?.id
  view.value = 'history'
  await nextTick()
  const target = back ? findEntryMenu(back) : findAddButton()
  target?.focus()
}

defineExpose({ showHistory, showForm })

watch(blocked, (now) => {
  if (!now && open.value) void loadEntries()
})

async function save() {
  const rows = await form.save(() => void refreshAfterChange())
  if (!rows) return
  if (rows.length === 0) return void leaveForm()
  left.begin(rows)
  view.value = 'left'
}

function ask(entry: CookLogEntryDetail) {
  removing.value = entry
  problem.value = null
  removeOpen.value = true
}

function focusAfterRemoval(at: number) {
  const menus = body.value?.querySelectorAll<HTMLElement>('[data-cook-log-menu]')
  const next = menus && menus.length > 0 ? menus[Math.min(at, menus.length - 1)] : findAddButton()
  next?.focus()
}

async function remove() {
  if (!removing.value || working.value) return
  working.value = true
  problem.value = null
  try {
    const at = entries.value?.findIndex((entry) => entry.id === removing.value?.id) ?? 0
    await removeCookLogEntry(props.recipeId, removing.value.id)
    removeOpen.value = false
    await refreshAfterChange()
    await nextTick()
    setTimeout(() => focusAfterRemoval(at), 0)
  } catch (error) {
    problem.value = getFailureMessage(error)
  } finally {
    working.value = false
  }
}

const title = computed(() => ({ history: 'How it went', form: 'How was it?', left: 'What is left?' })[view.value])
</script>

<template>
  <AppSidePanel v-model:open="open" :title="title" :description="{ history: undefined, form: recipeTitle, left: 'Changes your pantry.' }[view]">
    <template #actions>
      <AppButton v-if="view === 'history'" variant="secondary" label="I cooked this" icon="lucide:plus" :disabled="blocked" data-cook-log-add @click="startForm()" />
    </template>
    <div ref="body" data-cook-history :data-view="view">
      <CookLogFields v-if="view === 'form'" :model-value="form" :recipe-id="recipeId" :form-id="formId" @submit="save" />
      <PantryUseRows v-else-if="view === 'left'" :form="left" />
      <template v-else>
        <p v-if="blocked" class="mb-2 text-sm text-ink-muted" data-cook-log-offline>The list of cooks needs a connection.</p>
        <div v-else-if="failure && !entries" class="space-y-3">
          <AppAlert>{{ failure }}</AppAlert>
          <AppButton variant="secondary" label="Try again" @click="loadEntries" />
        </div>
        <p v-else-if="!entries" class="text-ink-muted">Loading…</p>
        <p v-if="entries && entries.length === 0" data-cook-log-none>Not cooked yet.</p>
        <ol v-else-if="entries" class="-mx-5 divide-y divide-line border-t border-line" data-cook-log-entries>
          <CookHistoryEntry v-for="entry in entries" :key="entry.id" :entry="entry" :recipe-yield="recipeYield" :blocked="blocked" :read-tone="readTone" @edit="startForm(entry)" @remove="ask(entry)" />
        </ol>
      </template>
      <AppDialog v-model:open="removeOpen" title="Delete this cook?">
        <p>The cook{{ removing ? ` on ${formatDateInWords(removing.cookedOn)}` : '' }} and its verdicts are removed.</p>
        <template #actions>
          <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removeOpen = false" />
          <AppButton variant="danger" label="Delete cook" :loading="working" data-cook-log-confirm-delete @click="remove" />
        </template>
      </AppDialog>
    </div>
    <template v-if="view !== 'history'" #foot>
      <PantryUseButtons v-if="view === 'left'" :form="left" @close="leaveForm" />
      <CookLogFoot v-else :form-id="formId" :working="form.working" :loading="form.loadingEaters" @cancel="leaveForm" />
    </template>
  </AppSidePanel>
</template>
