/** What a step's foot says comes next: "Then " and the step's first sentence; empty for a step with no words. */
export function describeNextStep(text: string): string {
  const sentence = text.trim().split(/\n|(?<=[.!?])(?=\s)/)[0]!.trim().replace(/\.$/, '')
  if (!sentence) return ''
  if (/^then\b/i.test(sentence)) return sentence
  const keepsCapital = /^I\b/.test(sentence) || /^.\p{Lu}/u.test(sentence)
  return `Then ${keepsCapital ? sentence : sentence.charAt(0).toLowerCase() + sentence.slice(1)}`
}
