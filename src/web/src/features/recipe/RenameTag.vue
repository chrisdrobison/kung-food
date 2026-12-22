<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import { toFailure, renameTag } from './recipeSource'
import { getTagNameRefusal, type TagCount } from './tags'

const props = defineProps<{ tags: readonly TagCount[] }>()
const emit = defineEmits<{ renamed: [from: string, to: TagCount] }>()

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const open = ref(false)
const from = ref('')
const name = ref('')
const error = ref<string | undefined>()
const working = ref(false)

const options = computed(() => props.tags.map((tag) => ({ label: tag.label, value: tag.label })))

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

function start() {
  from.value = props.tags[0]?.label ?? ''
  name.value = ''
  error.value = undefined
  open.value = true
  void focus('select')
}

function stop() {
  open.value = false
  void focus('[data-tag-rename-open]')
}

async function save() {
  if (working.value || !online.value) return
  error.value = getTagNameRefusal(name.value) ?? undefined
  if (error.value) return focus('[data-tag-rename-name] input')
  working.value = true
  try {
    const renamed = await renameTag(from.value, name.value)
    emit('renamed', from.value, renamed)
    stop()
  } catch (failed) {
    error.value = toFailure(failed).message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div ref="root" data-tag-rename>
    <form v-if="open" class="space-y-3 rounded-lg border border-line bg-surface p-3" novalidate @submit.prevent="save" @keydown.esc.stop.prevent="stop">
      <AppSelect v-model="from" label="Tag" name="tag-to-rename" :options="options" />
      <AppField
        v-model="name"
        label="New name"
        name="tag-new-name"
        autocomplete="off"
        hint="A tag with that name takes in these recipes."
        :error="error"
        data-testid="tag-new-name"
        data-tag-rename-name
        @update:model-value="error = undefined"
      />
      <div class="flex flex-wrap gap-2">
        <AppButton type="submit" label="Rename" :loading="working" :disabled="!online" data-tag-rename-save />
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-tag-rename-cancel @click="stop" />
      </div>
    </form>
    <AppButton v-else variant="quiet" label="Edit tags" :disabled="!online" data-tag-rename-open @click="start" />
    <p v-if="!online" class="text-sm text-ink-muted" data-tag-rename-offline>Renaming a tag needs a connection.</p>
  </div>
</template>
