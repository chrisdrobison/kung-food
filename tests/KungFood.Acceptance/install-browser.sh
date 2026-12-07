#!/usr/bin/env bash
# One-time (and after a Playwright package bump): installs the Chromium the acceptance tests drive.
# Extra arguments go to Playwright, for example --with-deps on a bare Linux machine.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
configuration="${CONFIGURATION:-Debug}"
dotnet build "$here/KungFood.Acceptance.csproj" --configuration "$configuration" --nologo --verbosity quiet
pwsh "$here/bin/$configuration/net11.0/playwright.ps1" install "$@" chromium
