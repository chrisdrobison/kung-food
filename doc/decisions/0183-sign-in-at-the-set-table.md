# 0183: Sign in has a set table, one main button and the way used last

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 568, the seventeenth slice of [the design upgrade](../plans/12-design-upgrade.md). Sign in showed two forms and Google at once, register had two submit buttons, and a new account was dropped on an empty app. It changes [0119](0119-sign-in-with-a-password.md), [0140](0140-invitation-links-in-the-web-app.md) and [0141](0141-sign-up-mode.md) in the web app only.

## Decision

1. **One layout** (`EntryPage`) for sign in, register, forgot, reset, the invitation and welcome: the dark green with three dishes on the left from 1024 px, a band on top when narrower.
2. **The passkey is the main button.** Google, "Use a password" and the row under them appear together once the server has answered or could not be asked. The password form is `?way=password`.
3. **The device keeps the account's id, its name and the way used last** in local storage, never the email. Sign in then shows that one way.
4. **A way counts when it worked.** Pressing Google leaves a marker in session storage; finding a session with the marker there makes the way Google.
5. **Register is one form**; a button turns the password on and off.
6. **A new passkey or password account going nowhere lands on `/welcome`.**
7. **Offline switches the ways off**, with "Try again", also when the browser reports the connection dropped. Once it returns they come on only after the server has said what it offers.
8. **Every password field can be shown.**

## Why

1. One filled button says what to do; the others stay one press away.
2. A returning person should not have to remember which of three they used.
3. A button that appears under a moving finger is pressed by mistake, so they arrive together.

## Differs from the drawings on purpose

1. The offline notice has a "Try again" button.
2. A new account is not welcomed when made with Google: the web app is not told that it is new.
3. The invitation page does not name the household or who invited.

## Costs accepted

1. The name stays on a shared device after signing out. Deleting your account on this device removes it; another device keeps the name until someone else signs in there.
2. The Google way is noted by a marker, not told by the server. A Google sign-in from "Sign in again" is not noted.
3. The welcome page's household line is left out when the household cannot be read.
4. A Google sign-in left halfway can be recorded as the way when another tab signs in before this one is loaded again.
5. When Google was the last way and the server stopped offering it, its button shows until the server answers, then all the ways replace it; hiding it would delay every returning Google user.

## Not built

A list of several people on one device; a welcome for a Google account; the consent page's new look.

## Not chosen

1. **The email kept on the device.** A name is enough to say who, and an email is worth more to whoever finds it.
2. **The server saying how an account last signed in.** It would answer a visitor who is not signed in.
