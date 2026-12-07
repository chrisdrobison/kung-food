# Phase 0 exit: iPhone check

Owner checklist for issue 68, acceptance criteria 2 and 3. They need a real iPhone in Safari and cannot be run in a desktop or headless browser. Criterion 1 (2× matches the golden fixtures) is covered by the web tests. Nothing below has been run. The owner decided on 2026-12-07 to skip this check for the Phase 0 exit, so these criteria are unverified, not passed. The checklist stays for whenever it is run.

## Before you start

1. Open the deployed app (HTTPS) in Safari on the iPhone and sign in with a passkey.
2. Note the iOS and Safari versions.

## Criterion 2: offline after reopening the installed app

1. Share, Add to Home Screen. Open Kung Food from the new icon.
2. Recipes, open "Sample lentil and potato soup". Wait a few seconds so the first visit finishes.
3. Close the app (swipe it away). Turn on airplane mode, and confirm Wi-Fi is off.
4. Open Kung Food from the home screen. Expect: the recipe list opens without a sign-in screen; the soup opens.
5. Choose 2×. Expect red lentils 2 cups, vegetable stock 4 cups, coconut milk 1½ cups, potatoes 2 lb, garlic 8 cloves.
6. Choose Metric. Expect red lentils 475 mL, potatoes 900 g.
7. Close and reopen the app, still offline. Expect 2× and Metric to be remembered.

## Criterion 3: screen stays on

1. With the recipe open, set Auto-Lock (Settings, Display and Brightness) to 30 seconds. Leave the phone untouched for 90 seconds. Expect the screen to stay on.
2. Lock the phone and unlock it, return to the app. Wait 90 seconds again. Expect the screen to stay on (the lock is asked for again when the app becomes visible).
3. Go back to the recipe list and wait 60 seconds. Expect the screen to sleep as normal.
4. Repeat step 1 in a Safari tab instead of the installed app. Note any difference.

## Record the result

Add a section "Phase 0 exit: iPhone check" to [the frontend spike results](../research/09-frontend-spike-results.md) (this closes its "Not done" item 1), and tick below.

| Check | Pass or fail | Device, iOS version, date | Notes |
|---|---|---|---|
| Offline, installed app | | | |
| Scaling and units offline | | | |
| Choice remembered | | | |
| Screen stays on, installed app | | | |
| Screen stays on, Safari tab | | | |
