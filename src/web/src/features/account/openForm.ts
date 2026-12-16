import { inject, provide, ref, type InjectionKey, type Ref } from 'vue'

const key: InjectionKey<Ref<string | null>> = Symbol('openForm')

/** The account page holds the name of the one inline form that is open; opening another closes it. */
export function provideOpenForm() {
  const open = ref<string | null>(null)
  provide(key, open)
  return open
}

export const useOpenForm = () => inject(key, () => ref<string | null>(null), true)

export const formKey = {
  household: 'household',
  addEater: 'add-eater',
  renameEater: (id: string) => `rename-eater:${id}`,
}
