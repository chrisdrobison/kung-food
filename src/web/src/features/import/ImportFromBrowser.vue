<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { cleanPage, pageFrom, readyWord, type SentPage } from './importBookmark'
import { startPageImportOf } from './importSource'

const waitMs = 10_000

const router = useRouter()
const heading = ref<HTMLElement | null>(null)
const page = ref<SentPage | null>(null)
const timedOut = ref(!window.opener)
const problem = ref<string>()
const working = ref(false)

const state = computed(() => (page.value ? 'arrived' : timedOut.value ? 'none' : 'waiting'))
const announcement = computed(() =>
  state.value === 'arrived' ? 'A page arrived. Import this page?' : state.value === 'none' ? 'No page arrived.' : 'Waiting for the page.',
)

let timer: ReturnType<typeof setTimeout> | undefined

function onMessage(event: MessageEvent) {
  const sent = pageFrom(event, window.opener)
  if (!sent) return
  page.value = sent
  window.removeEventListener('message', onMessage)
  clearTimeout(timer)
}

onMounted(async () => {
  window.addEventListener('message', onMessage)
  await nextTick()
  heading.value?.focus()
  if (!window.opener) return
  window.opener.postMessage(readyWord, '*')
  timer = setTimeout(() => (timedOut.value = true), waitMs)
})

onBeforeUnmount(() => {
  window.removeEventListener('message', onMessage)
  clearTimeout(timer)
})

watch(state, async () => {
  await nextTick()
  heading.value?.focus()
})

async function send() {
  if (!page.value || working.value) return
  working.value = true
  problem.value = undefined
  try {
    const started = await startPageImportOf(page.value.url, cleanPage(page.value.html))
    await router.replace({ name: 'import', params: { importId: started.id } })
  } catch (failure) {
    const reason = failureOf(failure)
    problem.value =
      reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div class="space-y-4 p-4 md:p-6 sm:max-w-xl" data-import-from-browser :data-state="state">
    <p class="sr-only" role="status" aria-live="polite" aria-atomic="true">{{ announcement }}</p>
    <template v-if="state === 'arrived' && page">
      <h1 ref="heading" tabindex="-1" class="text-2xl font-semibold outline-none">Import this page?</h1>
      <div class="[overflow-wrap:anywhere]">
        <p v-if="page.title.trim()" class="font-medium" data-page-title>{{ page.title.trim() }}</p>
        <p class="text-sm text-ink-muted" data-page-host>{{ page.host }}</p>
      </div>
      <AppAlert v-if="problem" title="The import was not started">{{ problem }}</AppAlert>
      <AppButton label="Import recipe" :loading="working" data-import-page @click="send" />
    </template>
    <template v-else-if="state === 'none'">
      <h1 ref="heading" tabindex="-1" class="text-2xl font-semibold outline-none">No page arrived</h1>
      <p>Press the bookmark again on the recipe's page, or paste the recipe's text.</p>
      <AppButton label="Paste text" :to="{ path: '/recipes/import', query: { source: 'text' } }" />
    </template>
    <h1 v-else ref="heading" tabindex="-1" class="text-2xl font-semibold outline-none">Waiting for the page…</h1>
  </div>
</template>
