---
title: Install the app
description: Install Kung Food on a phone or computer, share recipes to it, import with the bookmarklet, and use it offline.
---

# Install the app

The Kung Food web app is a progressive web app (PWA). Installed, it opens in its own window, works offline for what it has already loaded, and can receive recipes from the system share sheet.

:::caution[Untested on real devices]

Offline use after reopening the installed app, the screen wake lock and the share target have been checked in desktop Chrome and a headless browser, not yet on a real iPhone or Android phone. The Apple Shortcut has not been tried on a device. [Open an issue](https://github.com/chrisdrobison/kung-food/issues) if something behaves differently.

:::

## Requirements

- The site is served over HTTPS. Browsers register the service worker only in a secure context (HTTPS or `localhost`), so without it the app neither installs nor works offline. See [Put it behind HTTPS](self-hosting/proxy.md).
- One online visit while signed in. The app shell is cached on that visit; recipes are kept as they are opened.

## Installation

| Device | Browser | Steps |
|---|---|---|
| iPhone, iPad | Safari | **Share** → **Add to Home Screen** → **Add**. |
| Android | Chrome | Menu (⋮) → **Install app** or **Add to Home screen**. |
| Android | Edge, Samsung Internet | Menu → **Add to phone** or **Add page to** → **Home screen**. |
| Windows, macOS, Linux, ChromeOS | Chrome, Edge | The install icon at the right of the address bar, or menu → **Install Kung Food**. |

Each installation belongs to the server it was installed from. To use a second Kung Food server, install it separately from that server's address.

## Updates

The app checks for a new version when it opens. When one is ready, the notice **A new version is ready** offers **Update**, which reloads into it, and **Later**, which dismisses the notice. The app is not swapped to a new version without asking.

## Sharing to Kung Food

Sharing a recipe page or a caption to Kung Food opens the import page filled in: a shared address in **Web address**, or shared text in **Pasted text**. Nothing is imported until you press **Import recipe**. If you are signed out, the page fills in after you sign in.

Only links and text can be shared, not files or photos. Use **File** on the import page for a PDF, Word document or photo.

![The import page on a phone, filled in from a shared recipe page](@site/screenshots/431-share-target/phone-390-shared-page.webp)

### Android, ChromeOS and Windows

On browsers that support the [Web Share Target API](https://developer.mozilla.org/docs/Web/Progressive_web_apps/Manifest/Reference/share_target) (Chrome and Edge), the installed app is listed in the share sheet.

1. On a recipe page, or in any app with a caption or text, open the share sheet and choose **Kung Food**.
2. Review the import page and press **Import recipe**.

### iPhone and iPad

Safari has no Web Share Target, so the installed app is not listed in the share sheet. An Apple Shortcut that opens the import page does the same job.

To create it, in the Shortcuts app:

1. Press **+** and name the shortcut **Import to Kung Food**.
2. Open the shortcut's details (ⓘ) and turn on **Show in Share Sheet**.
3. In the **Receive** action that appears at the top, choose **URLs** and **Text** as the accepted types, and clear the others.
4. Add a **URL Encode** action. Its input is the **Shortcut Input**.
5. Add an **Open URLs** action. Type your server's import address followed by `?text=`, then insert the **URL Encoded Text** variable after it:

   ```text
   https://recipes.example.com/recipes/import?text=[URL Encoded Text]
   ```

To use it, open the share sheet on a recipe page or a caption and choose **Import to Kung Food**.

The shortcut opens the import page in Safari, not in the Home Screen app. iOS keeps their sign-ins separate, so sign in to Kung Food in Safari once. Each person makes the shortcut on their own device.

If you'd rather not make a shortcut, use the [bookmarklet](#import-bookmarklet) in Safari, or copy the address and paste it on the import page.

## Import bookmarklet

The **Import to Kung Food** bookmarklet sends the page open in your browser to Kung Food. Use it for sites that block the server's fetch, or for pages you have to sign in to read. The server does not fetch the page itself: the browser sends its HTML, with scripts, styles, embedded images and form fields removed.

It is on the import page (**Recipes** → **Add** → **Web address**), under **Import from your browser**.

![The Import from your browser section of the import page](@site/screenshots/376-import-bookmark/desktop-import-page-bookmark.webp)

### Desktop

1. Drag **Import to Kung Food** to the bookmarks bar.
2. On a recipe page, click the bookmark.
3. Kung Food opens in a new tab with the page. Press **Import recipe**.

If the browser blocks the new tab, allow pop-ups for the recipe site and click the bookmark again.

### Phone or tablet

Touch browsers can't drag a link to the bookmarks, so the bookmark is made by hand:

1. On the import page, press **Copy the code**.
2. Bookmark any page.
3. Edit that bookmark: name it **Import to Kung Food** and replace its address with the copied code.
4. On a recipe page, open the bookmarks and choose it.

In Chrome on Android, typing the bookmark's name in the address bar and choosing it from the suggestions also runs it.

The bookmarklet carries the address of the server it was copied from. After moving Kung Food to a new address, copy it again.

## Offline use

After an online visit, the installed app opens without a connection. Data is kept on the device in IndexedDB, per household, and is cleared on sign-out.

| Feature | Offline |
|---|---|
| Recipes | Recipes opened before can be read, scaled and cooked from. Recipes never opened on this device are listed by title only. Photos are not kept. |
| Search | Searches the titles of all recipes and the ingredients of the recipes kept on the device, without typo tolerance. |
| Cook mode | Works for any recipe opened before, timers included. |
| Shopping list | Ticks, items added by hand and removals are queued and sent in order when the connection returns. Adding a recipe, removing a recipe's share and **Clear checked** need a connection. |
| Week plan | Shows the week as last read. Changes need a connection. |
| Everything else | Needs a connection: import, editing, cookbooks, pantry, account. |

## Device features

| Feature | Where | Notes |
|---|---|---|
| Screen wake lock | Cook mode | Keeps the screen on while cook mode is open. If the browser refuses (for example in low-power mode), the screen sleeps as usual. |
| Timer alerts | Cook mode | A sound, and a vibration where the device supports it. There is no alert while the app is closed. |
| Camera | Recipe editor, import page (**File**), pantry | **Take a photo** opens the rear camera on a phone. In the editor and on the import page, a photo can be cropped and rotated before it is sent. |
| Barcode scanning | **Pantry** → **Scan** (the barcode icon on a phone) | Reads a product barcode with the camera. Browsers without the `BarcodeDetector` API, such as Safari, use a decoder the app serves itself. |
| Calendar subscription | **Plan** → **⋯** → **Calendar feed** → **Turn on** | **Subscribe** opens the feed as a `webcal:` link in the device's calendar app. Each planned meal is an all-day event. Anyone with the address can read the plan. |

## Next steps

- [Connect Claude or ChatGPT](connect.md) to use Kung Food from your own assistant.
- [ADR 0011](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/0011-pwa-shell.md), [ADR 0100](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/0100-importing-the-page-open-in-the-browser.md) and [ADR 0124](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/0124-sharing-to-the-installed-app.md) record how the service worker, the bookmarklet and the share target work.
