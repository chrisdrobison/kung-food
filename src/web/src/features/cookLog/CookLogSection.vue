<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { CookLogEntryDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { formatFactor } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeModel'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import CookLogDialog from './CookLogDialog.vue'
import { formatDateInWords, formatScaleText, formatTimesCooked, getVerdictTone } from './cookLog'
import { getFailureMessage, removeCookLogEntry } from './cookLogSource'
import { useCookLog } from './useCookLog'

const props = defineProps<{
  recipeId: string
  scale: string
  offline?: boolean
}>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const { summary, entries, loadEntries, refreshAfterChange } = useCookLog(props.recipeId)
if (!blocked.value) void loadEntries()

const editing = ref<CookLogEntryDetail | null>(null)
const editOpen = ref(false)
const removing = ref<CookLogEntryDetail | null>(null)
const removeOpen = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)

const section = ref<HTMLElement | null>(null)
const shown = computed(() => summary.value !== null || (entries.value?.length ?? 0) > 0)
const times = computed(() => Number(summary.value?.timesCooked ?? 0))
const formatEntryScale = (entry: CookLogEntryDetail) => formatFactor(parseScale(formatScaleText(entry.scale)))

function edit(entry: CookLogEntryDetail) {
  editing.value = entry
  editOpen.value = true
}

function ask(entry: CookLogEntryDetail) {
  removing.value = entry
  problem.value = null
  removeOpen.value = true
}

function focusAfterRemoval(at: number) {
  const menus = section.value?.querySelectorAll<HTMLElement>('[data-cook-log-entry] [data-cook-log-menu]')
  const next = menus && menus.length > 0 ? menus[Math.min(at, menus.length - 1)] : document.querySelector<HTMLElement>('[data-cooked-this]')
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
</script>

<template>
  <section v-if="shown" ref="section" class="mt-8 border-t border-line pt-4" aria-labelledby="cook-log-heading" data-cook-log-section>
    <h2 id="cook-log-heading" class="text-lg font-semibold">Cooked</h2>
    <div v-if="summary" class="mt-2 space-y-2" data-cook-log-summary>
      <p class="text-ink-muted" data-cook-count>{{ formatTimesCooked(times) }}</p>
      <ul v-if="summary.verdicts.length > 0" class="flex flex-wrap gap-2" aria-label="Latest verdicts" data-latest-verdicts>
        <li v-for="verdict in summary.verdicts" :key="verdict.eaterId" data-latest-verdict>
          <AppChip :label="`${verdict.eaterName}: ${verdict.verdict}`" :tone="getVerdictTone(verdict.verdict)" />
        </li>
      </ul>
    </div>

    <ol v-if="entries && entries.length > 0" class="mt-4 divide-y divide-line" data-cook-log-entries>
      <li v-for="entry in entries" :key="entry.id" class="space-y-1 py-3" data-cook-log-entry>
        <div class="flex items-start justify-between gap-2">
          <p class="min-w-0 font-medium">
            {{ formatDateInWords(entry.cookedOn) }}<span v-if="formatScaleText(entry.scale) !== '1'" class="font-normal text-ink-muted"> · {{ formatEntryScale(entry) }}</span>
          </p>
          <AppMenu
            :label="`More for the cook on ${formatDateInWords(entry.cookedOn)}`"
            :items="[
              {
                label: 'Edit',
                icon: 'lucide:pencil',
                disabled: blocked,
                data: { 'data-cook-log-edit': '' },
                onSelect: () => edit(entry),
              },
              {
                label: 'Delete',
                icon: 'lucide:trash-2',
                danger: true,
                disabled: blocked,
                data: { 'data-cook-log-delete': '' },
                onSelect: () => ask(entry),
              },
            ]"
          >
            <template #trigger><AppIconButton icon="lucide:ellipsis" :label="`More for the cook on ${formatDateInWords(entry.cookedOn)}`" data-cook-log-menu /></template>
          </AppMenu>
        </div>
        <p v-if="entry.note" class="break-words whitespace-pre-line">
          {{ entry.note }}
        </p>
        <ul v-if="entry.verdicts.length > 0" class="space-y-0.5">
          <li v-for="verdict in entry.verdicts" :key="verdict.eaterId" class="break-words" data-entry-verdict>
            {{ verdict.eaterName }}: {{ verdict.verdict }}<span v-if="verdict.note" class="text-ink-muted"> — {{ verdict.note }}</span>
          </li>
        </ul>
      </li>
    </ol>
    <p v-if="blocked" class="mt-2 text-sm text-ink-muted" data-cook-log-offline>The list of cooks and changing it need a connection.</p>
  </section>

  <CookLogDialog v-if="editing" v-model:open="editOpen" :recipe-id="recipeId" :scale="scale" :entry="editing" @saved="refreshAfterChange" />
  <AppDialog v-model:open="removeOpen" title="Delete this cook?">
    <div class="space-y-3">
      <p>
        The cook{{ removing ? ` on ${formatDateInWords(removing.cookedOn)}` : '' }}
        and its verdicts are removed.
      </p>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removeOpen = false" />
      <AppButton variant="danger" label="Delete cook" :loading="working" data-cook-log-confirm-delete @click="remove" />
    </template>
  </AppDialog>
</template>
