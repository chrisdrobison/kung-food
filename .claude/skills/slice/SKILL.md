---
name: slice
description: Deliver one Kung Food slice from issue to open pull request, or clean up after one merges. Use when starting or continuing a slice, choosing the next work ("continue"), or when the user says a PR is merged or asks to clean up.
---

# Slice

One session delivers one slice: one issue, one branch, one pull request. The session is archived when the PR merges, so anything the next session needs goes in the repo, the issue or the PR.

**The PR merged, or the user says "clean up"?** Follow [CLEANUP.md](CLEANUP.md) instead of the steps below.

## 1. Pick

Skip this when the user named the work. Otherwise take the next slice of a large open epic (label `epic`, GitHub project 3) over small "Not built" leftovers, which wait until the user asks. If several epics are open, recommend one and ask.

Done when the user has named or agreed the work.

## 2. Issue

Read the epic, its plan and the ADRs it builds on, then settle the design yourself: the rules, the numbers, the words on screen, what is left out. Open an issue labelled `slice` (or `bug`, `platform`) with What, Given/When/Then scenarios and Not in this slice. Add it to the project and set it In Progress (commands in [CLEANUP.md](CLEANUP.md#project-commands)). Rename the session for the slice with `set_session_title` (session `self`): a few words and the issue number, e.g. "Share target slice #431".

Done when every scenario is checkable, an implementer would have no design question left, and the session's title names the slice.

## 3. Build

Cut the branch `<issue>-<slug>` from the current `origin/main`, in a worktree. Always branch from `main`, never from another open PR.

Give the code and tests to a Sonnet sub-agent working in that worktree; keep design, the judging of the review and edits of a few lines yourself. The brief is all it knows, so it holds:

- the issue number, the files and ADRs to read, and the design with its numbers and exact words
- one test tier for each behaviour, the failing test seen red first, and an honest report of which were not
- for new UI: one short sentence of explanation per section at most, longer text behind the info popover, and screenshots (below)
- the documents hard rule 6 in `CLAUDE.md` asks for; an accepted ADR keeps its original lines and gains "Added later: see ..."
- the limits: leave changes uncommitted, checks only through `./build.ps1`, the Docker lock below, no model calls, no `aws` or `claude` CLI, no reading `~/.aws`, stop only processes it started
- the report back: existing tests changed and why, each check with counts, choices the brief did not settle, what was not verified

Screenshots go in `doc/screenshots/<issue>-<slug>/` at desktop and phone width, from Vite with `/api` stubbed by Playwright. The script stays in the scratch folder.

## 4. Adversarial review

The review tries to break the slice: it assumes the change is wrong and looks for the proof. The builder's report is a claim, and so is your own sense that the design was right.

**Attack.** Give the diff to a fresh sub-agent on the main model, one that neither built nor designed it. Run `git add -N .` first so new files show in `git diff $(git merge-base origin/main HEAD)`. The brief holds:

- the issue number, that diff command, `CLAUDE.md`, and the slice README and ADRs that apply; leave out the builder's report and your own opinion of the change
- the job: refute that each scenario in the issue is met, then attack the rest:
  - another household's data reached, or an access policy missing
  - empty, repeated, concurrent and out-of-order input; a failure halfway through a write; data saved before this change
  - quantities rounded or changed in storage; AI output saved without a member accepting it
  - tests that would still pass with the behaviour broken, and a rule tested in two tiers
  - hard rules broken, and docs or screen text that say more than was built
- the proof each finding needs: `file:line`, the input or state, the wrong result, and how bad it is. Suspicions without proof are listed apart
- the limits: read only, no edits, no model calls, no `aws` or `claude` CLI
- the report back: the findings, and for each scenario and attack above what was tried and why it held

**Judge.** Read the whole diff and every screenshot yourself, looking for what the reviewer missed as well as walls of UI text and comments that restate code. Check each finding and suspicion against the code: it is confirmed, or refuted by a line you can point to.

**Fix.** A confirmed behaviour bug gets a failing test first, then the fix. A confirmed finding you leave goes in the PR under Worth a look, with the reason. When a fix changes behaviour, send the new diff to another fresh reviewer. After three rounds, take what is still open to the user.

Done when every scenario has survived an attack, the last round confirmed nothing that needs a behaviour change, every finding is fixed, refuted or noted for the PR, and `git status` shows no backup file, temporary page or generated `*.feature.cs`.

## 5. Check

Commit, merge `origin/main` in, then run only the quick format and warnings check yourself:

```
./build.ps1 Build --configuration Release
```

A Debug build reformats `build/build.cs`; restore it with `git checkout build/build.cs`.

CI runs every other check, on the open PR: it is faster than this machine. Do not run `./build.ps1 All` or the Docker tiers before pushing. Run them here only when GitHub cannot (a usage limit, an outage), and say so in the PR.

For that case, and for a single tier you need while building: `All`, `Test-Integration`, `Test-Acceptance`, `Test-Docker` and `Run` use Docker, which every session shares. Take the lock first and release it when the run ends, pass or fail:

```
LOCK="$(git rev-parse --path-format=absolute --git-common-dir)/docker.lock"
until mkdir "$LOCK" 2>/dev/null; do sleep 20; done
./build.ps1 All
rmdir "$LOCK"
```

Run it in the background. Release only a lock you took; if one seems abandoned, ask the user. `pgrep -f "KungFood.AppHost/bin"` finds a system the user is running, which makes these tiers fail: ask them to stop it.

Done when the Release build exits 0 on the commit you will push.

## 6. Pull request

Push and open the PR against `main` without asking. The body starts with `Closes #<issue>`, then What it does, Screenshots, Worth a look, Tests, Checks (what ran here, with counts; the rest is CI's), Not checked. Embed screenshots by raw GitHub URL pinned to the commit SHA. Say plainly which tests were never seen failing and what nobody has tried.

CI does the checking: read its result with the PR tools, fix what fails and push again. Take in `main` with a merge commit, never a rebase or force-push.

Done when the PR is open and the user knows what to try, what to doubt, and that merging is theirs.

## Standing limits

- The repository is public. Keep the user's photos, recipes, addresses and machine paths out of it; fixtures are invented.
- A real model call costs money and needs the user's yes each time. Never change anything in AWS.
- AI proposals a member confirms need only be close. Make correcting them easy instead of tuning again.
- Evaluation and spike programs stay in the scratch folder; their findings go in the ADR.
