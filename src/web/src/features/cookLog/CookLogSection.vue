<script setup lang="ts">
import { computed, ref } from 'vue'
import type { CookLogEntryDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { factorWords } from '@/features/recipe/servings'
import { parseScale } from '@/features/recipe/recipeView'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppDialog from '@/ui/AppDialog.vue'
import CookLogDialog from './CookLogDialog.vue'
import { dateInWords, scaleText, timesWords, todayLocal, verdictTone, whenWords } from './cookLog'
import { failureMessage, removeCook } from './cookLogSource'
import { useCookLog } from './useCookLog'

const props = defineProps<{ recipeId: string; scale: string; offline?: boolean }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const { summary, entries, loadEntries, changed } = useCookLog(props.recipeId)
if (!blocked.value) void loadEntries()

const today = todayLocal()
const editing = ref<CookLogEntryDetail | null>(null)
const editOpen = ref(false)
const removing = ref<CookLogEntryDetail | null>(null)
const removeOpen = ref(false)
const working = ref(false)
const problem = ref<string | null>(null)

const times = computed(() => Number(summary.value?.timesCooked ?? 0))
const entryScale = (entry: CookLogEntryDetail) => factorWords(parseScale(scaleText(entry.scale)))

function edit(entry: CookLogEntryDetail) {
  editing.value = entry
  editOpen.value = true
}

function ask(entry: CookLogEntryDetail) {
  removing.value = entry
  problem.value = null
  removeOpen.value = true
}

async function remove() {
  if (!removing.value || working.value) return
  working.value = true
  problem.value = null
  try {
    await removeCook(props.recipeId, removing.value.id)
    removeOpen.value = false
    await changed()
  } catch (error) {
    problem.value = failureMessage(error)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <section class="mt-8 border-t border-line pt-4" aria-labelledby="cook-log-heading" data-cook-log-section>
    <h2 id="cook-log-heading" class="text-lg font-semibold">Cooked</h2>
    <div v-if="summary" class="mt-2 space-y-2" data-cook-log-summary>
      <p data-last-cooked-text>
        Last cooked {{ whenWords(summary.lastCookedOn, today) }}<span class="text-ink-muted"> ({{ dateInWords(summary.lastCookedOn) }})</span>
      </p>
      <p class="text-ink-muted" data-cook-count>{{ timesWords(times) }}</p>
      <ul v-if="summary.verdicts.length > 0" class="flex flex-wrap gap-2" aria-label="Latest verdicts" data-latest-verdicts>
        <li v-for="verdict in summary.verdicts" :key="verdict.eaterId" data-latest-verdict>
          <AppChip :label="`${verdict.eaterName}: ${verdict.verdict}`" :tone="verdictTone(verdict.verdict)" />
        </li>
      </ul>
    </div>
    <p v-else class="mt-2 text-ink-muted" data-cook-log-none>Not cooked yet.</p>

    <ol v-if="entries && entries.length > 0" class="mt-4 divide-y divide-line" data-cook-log-entries>
      <li v-for="entry in entries" :key="entry.id" class="space-y-1 py-3" data-cook-log-entry>
        <p class="font-medium">
          {{ dateInWords(entry.cookedOn) }}<span v-if="scaleText(entry.scale) !== '1'" class="font-normal text-ink-muted"> · {{ entryScale(entry) }}</span>
        </p>
        <p v-if="entry.note" class="break-words whitespace-pre-line">{{ entry.note }}</p>
        <ul v-if="entry.verdicts.length > 0" class="space-y-0.5">
          <li v-for="verdict in entry.verdicts" :key="verdict.eaterId" class="break-words" data-entry-verdict>
            {{ verdict.eaterName }}: {{ verdict.verdict }}<span v-if="verdict.note" class="text-ink-muted"> — {{ verdict.note }}</span>
          </li>
        </ul>
        <div class="flex gap-2">
          <AppButton variant="quiet" label="Edit" :aria-label="`Edit the cook on ${dateInWords(entry.cookedOn)}`" :disabled="blocked" data-cook-log-edit @click="edit(entry)" />
          <AppButton variant="quiet" label="Delete" :aria-label="`Delete the cook on ${dateInWords(entry.cookedOn)}`" :disabled="blocked" data-cook-log-delete @click="ask(entry)" />
        </div>
      </li>
    </ol>
    <p v-if="blocked" class="mt-2 text-sm text-ink-muted" data-cook-log-offline>The list of cooks and changing it need a connection.</p>

    <CookLogDialog v-if="editing" v-model:open="editOpen" :recipe-id="recipeId" :scale="scale" :entry="editing" @saved="changed" />
    <AppDialog v-model:open="removeOpen" title="Delete this cook?">
      <div class="space-y-3">
        <p>
          This removes the cook{{ removing ? ` on ${dateInWords(removing.cookedOn)}` : '' }} and its verdicts. The recipe itself stays.
        </p>
        <AppAlert v-if="problem">{{ problem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="removeOpen = false" />
        <AppButton variant="danger" label="Delete cook" :loading="working" data-cook-log-confirm-delete @click="remove" />
      </template>
    </AppDialog>
  </section>
</template>
