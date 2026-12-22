import { getSignUps, setSignUps, type SignUpSettings } from '@/api'

export type SignUpChoice = SignUpSettings['mode']

export async function loadSignUps(): Promise<SignUpChoice> {
  return (await getSignUps()).data.mode
}

export async function saveSignUps(mode: SignUpChoice) {
  await setSignUps({ body: { mode } })
}
