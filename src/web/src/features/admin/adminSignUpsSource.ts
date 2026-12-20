import { getSignUps, setSignUps, type SignUps } from '@/api'

export type SignUpChoice = SignUps['mode']

export async function loadSignUps(): Promise<SignUpChoice> {
  return (await getSignUps()).data.mode
}

export async function saveSignUps(mode: SignUpChoice) {
  await setSignUps({ body: { mode } })
}
