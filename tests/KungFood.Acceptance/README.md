# KungFood.Acceptance

A few journeys, written in Gherkin in the glossary's words and run in a real Chromium against the whole system the AppHost starts. Reqnroll.TUnit turns the `.feature` files into TUnit tests, so `dotnet test` runs them like every other tier.

The first journey (`Features/SigningIn.feature`): a new person creates an account with a passkey and lands on the signed-in home screen, then signs out and signs back in. The home screen is the recipes page today. The app shows no household name, so the journey proves the session by the display name in the account menu and the app shell around it.

## References

`AppHost` only, to start the system through `Aspire.Hosting.Testing` (hard rule 7). It references no other project of ours and never reads the database; `AcceptanceRules` enforces both.

## Rules

1. A step holds no logic and no selectors. It calls a screen (`Screens/`), and a screen finds things by role and label, never by CSS.
2. Wait on conditions with Playwright's auto-waiting and `Expect`. No sleeps.
3. Each scenario gets its own browser context with its own virtual passkey (`Support/Device.cs`, `VirtualAuthenticator.cs`) and its own account address, so scenarios share the one running system and never meet.
4. Keep journeys few. A behaviour that needs no browser belongs in Specs, Web.Tests or Vitest.

## Where things go

`Features/` the `.feature` files. `Steps/` step bindings, one class per feature. `Screens/` one driver per screen, plus `AppScreens`. `Support/` the system start, browser, hooks, virtual authenticator and failure evidence. Reqnroll writes `*.feature.cs` beside each feature at build; it is git-ignored.

## Browser

The first run on a machine needs Chromium (Playwright's own build, Chromium only, about 600 MB on disk with its headless shell, cached in `~/Library/Caches/ms-playwright` on macOS and `~/.cache/ms-playwright` on Linux; nothing is committed):

```
tests/KungFood.Acceptance/install-browser.sh              # add --with-deps on a bare Linux machine
```

Run it again after a Playwright package bump.

## Run

Docker must be running, and the web packages installed (`npm ci` in `src/web`). The AppHost starts once per run.

```
dotnet test --project tests/KungFood.Acceptance
ACCEPTANCE_HEADED=1 dotnet test --project tests/KungFood.Acceptance   # watch the browser
```

A failed scenario leaves `failure.png` and `trace.zip` under `TestResults/acceptance-artifacts/<scenario>/` at the repository root. Open the trace with `pwsh tests/KungFood.Acceptance/bin/Debug/net11.0/playwright.ps1 show-trace <trace.zip>`.
