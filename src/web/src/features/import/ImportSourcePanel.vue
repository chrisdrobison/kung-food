<script setup lang="ts">
import { computed } from 'vue'
import type { ImportDraftDetail } from '@/api'
import { gapsOf, hostOf, linkable, methodSentence, pageFacts } from './sourceFacts'

const props = defineProps<{ draft: ImportDraftDetail; sourceUrl: string; pastedText?: string | null; fileName?: string | null }>()

const pasted = computed(() => props.pastedText !== undefined)
const file = computed(() => pasted.value && props.fileName !== undefined)
const scan = computed(() => props.draft.method === 'ImageRead')
const host = computed(() => hostOf(props.sourceUrl))
const gaps = computed(() => gapsOf(props.draft, pasted.value))
const facts = computed(() => pageFacts(props.draft))
</script>

<template>
  <section v-if="pasted" aria-labelledby="import-source" class="space-y-3 rounded-lg border border-line bg-surface p-4" data-source-panel>
    <h2 id="import-source" class="text-lg font-semibold">{{ scan ? 'The file' : file ? "The file's text" : 'The pasted text' }}</h2>
    <p v-if="file && fileName" class="break-all font-semibold" data-source-file>{{ fileName }}</p>
    <p data-source-method>{{ methodSentence(draft.method, draft.unsplit) }}</p>

    <div v-if="gaps.length > 0" data-source-gaps>
      <h3 class="font-semibold">{{ scan ? 'What the file did not give' : 'What the text did not give' }}</h3>
      <ul class="list-disc pl-5">
        <li v-for="gap in gaps" :key="gap">{{ gap }}</li>
      </ul>
    </div>

    <div v-if="draft.notes.length > 0" data-source-notes>
      <h3 class="font-semibold">Notes in the text</h3>
      <ul class="list-disc space-y-1 pl-5">
        <li v-for="note in draft.notes" :key="note">{{ note }}</li>
      </ul>
      <p class="mt-1 text-sm text-ink-muted" data-source-left-out>Notes are not saved with the recipe yet.</p>
    </div>

    <div
      v-if="!scan"
      role="region"
      :aria-label="file ? 'The text taken from the file' : 'The text you pasted'"
      tabindex="0"
      class="max-h-96 overflow-auto whitespace-pre-wrap break-words rounded-md bg-sunken p-3 text-sm"
      data-pasted-text
    >{{ pastedText }}</div>
  </section>

  <section v-else aria-labelledby="import-source" class="space-y-3 rounded-lg border border-line bg-surface p-4" data-source-panel>
    <h2 id="import-source" class="text-lg font-semibold">The page</h2>
    <p>
      <a v-if="linkable(sourceUrl)" :href="sourceUrl" target="_blank" rel="noopener noreferrer" class="font-semibold underline" data-source-link>
        {{ draft.title || host }}<span class="sr-only"> (opens in a new tab)</span>
      </a>
      <span v-else class="font-semibold">{{ draft.title || host }}</span>
    </p>
    <p class="text-ink-muted" data-source-host>{{ host }}</p>
    <p data-source-method>{{ methodSentence(draft.method) }}</p>
    <p v-if="draft.author" data-source-author>Author: {{ draft.author }}</p>

    <div v-if="gaps.length > 0" data-source-gaps>
      <h3 class="font-semibold">What the page did not give</h3>
      <ul class="list-disc pl-5">
        <li v-for="gap in gaps" :key="gap">{{ gap }}</li>
      </ul>
    </div>

    <div v-if="draft.notes.length > 0" data-source-notes>
      <h3 class="font-semibold">Notes on the page</h3>
      <ul class="list-disc space-y-1 pl-5">
        <li v-for="note in draft.notes" :key="note">{{ note }}</li>
      </ul>
    </div>

    <div v-if="facts.length > 0" data-source-facts>
      <h3 class="font-semibold">Also on the page</h3>
      <dl class="grid grid-cols-[auto_1fr] gap-x-3">
        <template v-for="fact in facts" :key="fact.label">
          <dt class="text-ink-muted">{{ fact.label }}</dt>
          <dd>{{ fact.value }}</dd>
        </template>
      </dl>
    </div>
    <p v-if="facts.length > 0 || draft.notes.length > 0" class="text-sm text-ink-muted" data-source-left-out>
      The yield, times, notes and image are not saved with the recipe yet.
    </p>
  </section>
</template>
