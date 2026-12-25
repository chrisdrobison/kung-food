/** What the one side panel of the account page shows. */
export type AccountPanel =
  | { kind: 'person'; id: string; focusFood?: boolean }
  | { kind: 'add' }
  | { kind: 'household' }
  | { kind: 'data' }
  | { kind: 'sign-in' }
  | { kind: 'apps' }

/** Names a panel as the person or row that opens it does. */
export const buildPanelKey = (panel: AccountPanel) => (panel.kind === 'person' ? `person:${panel.id}` : panel.kind)
