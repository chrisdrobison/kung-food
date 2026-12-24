<script setup lang="ts">
import { computed, useId } from 'vue'
import { RouterLink } from 'vue-router'
import type { ImportListItem } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import DiscardImport from './DiscardImport.vue'
import { describeImport } from './describeImport'

const props = defineProps<{ item: ImportListItem; nested?: boolean; /** Whether this row's button is the page's filled one. */ filled?: boolean }>()
const emit = defineEmits<{ discarded: []; choose: []; paste: []; chooseAnother: [] }>()

const discardable = ['NeedsChoice', 'Drafted', 'Failed']
const statusId = useId()
const words = computed(() => describeImport(props.item, props.nested))
const actionLabels = { check: 'Check it', choose: 'Choose', paste: 'Paste it', chooseAnother: 'Choose another' }
const tones = { muted: 'text-ink-muted', good: 'font-semibold text-primary', bad: 'font-semibold text-tone-bad-ink' }
const label = computed(() => (words.value.action ? actionLabels[words.value.action] : ''))
const target = computed(() =>
  props.item.state === 'NeedsChoice'
    ? { name: 'import-start', query: { choose: props.item.id } }
    : { name: 'import', params: { importId: props.item.id } },
)

function act() {
  if (words.value.action === 'choose') emit('choose')
  else if (words.value.action === 'paste') emit('paste')
  else if (words.value.action === 'chooseAnother') emit('chooseAnother')
}
</script>

<template>
  <div class="flex flex-wrap items-center gap-x-3.5 gap-y-1 py-3" data-import-item :data-import-id="item.id" :data-state="item.state">
    <span aria-hidden="true" class="inline-flex size-11.5 shrink-0 items-center justify-center rounded-xl bg-tint">
      <AppIcon :name="words.icon" class="size-5" />
    </span>
    <div class="min-w-0 flex-[1_1_10rem]">
      <RouterLink
        :to="target"
        :replace="item.state === 'NeedsChoice'"
        :aria-describedby="statusId"
        class="relative text-[1.0625rem] font-semibold [overflow-wrap:anywhere] after:absolute after:inset-x-0 after:-inset-y-3 hover:underline"
        data-import-open
        >{{ words.name }}</RouterLink
      >
      <p :id="statusId" class="text-[0.9375rem]" data-import-status>
        <span class="text-ink-muted">{{ words.kind }} · </span>
        <span :class="tones[words.tone]" :data-import-failure="item.state === 'Failed' ? '' : undefined">{{ words.status }}</span>
      </p>
    </div>
    <div v-if="words.action || discardable.includes(item.state)" class="flex items-center gap-2 max-md:w-full max-md:pl-15">
      <AppButton
        v-if="words.action"
        :variant="filled ? 'primary' : 'secondary'"
        :label="label"
        :aria-label="`${label}: ${words.name}`"
        :to="words.action === 'check' ? target : undefined"
        :data-import-action="words.action"
        @click="act"
      />
      <span class="max-md:ml-auto">
        <DiscardImport
          v-if="discardable.includes(item.state)"
          bin
          :import-id="item.id"
          :state="item.state"
          :kind="item.kind"
          :name="words.name"
          @discarded="emit('discarded')"
        />
      </span>
    </div>
  </div>
</template>
