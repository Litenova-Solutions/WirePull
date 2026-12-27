# Chrome Web Store & Microsoft Edge Add-ons Submission Guide

Use this sheet to fill in the Chrome Web Store Developer Dashboard (and Microsoft Edge Add-ons) with zero guesswork.

## Package to Upload

Run `./extensions/chromium/pack.sh` and upload:

- `artifacts/wirepull-chromium-extension.zip`

## Store Listing Fields

- **Name:** `WirePull Download Manager`
- **Summary (132 chars max):** `Pull files at maximum HTTP/HTTPS speed: send links, media, and URL lists from your browser to the local WirePull native app.`
- **Category:** `Productivity` (or `Tools` on Edge Add-ons)
- **Language:** `English`
- **Official URL / Homepage:** `https://github.com/Litenova-Solutions/WirePull`
- **Support URL:** `https://github.com/Litenova-Solutions/WirePull/issues`
- **Privacy Policy URL:** `https://github.com/Litenova-Solutions/WirePull/blob/main/PRIVACY.md`

### Detailed Description

```text
WirePull Download Manager connects Chromium-family browsers (Chrome, Chromium, Brave, Vivaldi, and Edge) to the local WirePull Native AOT download manager for maximum HTTP/HTTPS download speed.

Features:
- Right-click any link, image, video, or audio element and choose "Download with WirePull".
- Highlight a list of HTTP/HTTPS URLs on any page and send the entire batch at once.
- Paste one or more URLs directly in the toolbar popup to check host connection status and queue downloads.
- Forwards page referer and session cookies strictly to your local WirePull app so authenticated downloads resume reliably.

Privacy:
- All communication stays strictly on your local machine over Chromium Native Messaging (solutions.litenova.wirepull).
- Zero analytics, zero telemetry, zero remote servers, and zero page content scripts.

Note: Requires the local WirePull desktop application installed on your computer.
```

## Privacy Practices & Permission Justifications

- **Single Purpose Description:**
  `Send user-selected HTTP/HTTPS links, media elements, and pasted URL lists from the browser to the user's local WirePull desktop download manager via Native Messaging.`
- **`contextMenus` justification:**
  `Adds "Download with WirePull" and "Download selected URLs with WirePull" to the browser right-click menu so users can explicitly trigger downloads.`
- **`nativeMessaging` justification:**
  `Communicates strictly with the user's locally installed WirePull desktop application (host name: solutions.litenova.wirepull) to enqueue downloads and check connection status.`
- **`cookies` justification:**
  `Reads cookies only for the exact target URL(s) when the user explicitly clicks "Download with WirePull", forwarding the Cookie header exclusively to the user's local WirePull desktop app so authenticated file downloads succeed. Cookies are never stored by the extension or transmitted to any third party.`
- **Host permissions (`http://*/*`, `https://*/*`) justification:**
  `Required solely by chrome.cookies.getAll({ url }) when the user triggers a download from any HTTP or HTTPS domain. No content scripts are injected and no pages are read or modified in the background.`
- **Remote code declaration:**
  `No, I am not using remote code.` (All JavaScript is self-contained inside the package.)
- **Data usage certification:**
  - Does this extension collect or transmit user data to remote servers? `No` (all handoff is strictly local via Native Messaging to the user's own desktop application).
  - Check the three certification boxes (no sale of data, no unrelated use, no creditworthiness use).

## Graphic Assets Ready to Upload (`extensions/chromium/store/`)

- **Store icon (`128x128`):** `extensions/chromium/icons/icon-128.png`
- **Small promo tile (`440x280`):** `extensions/chromium/store/promo-small-440x280.png`
- **Marquee promo tile (`1400x560`):** `extensions/chromium/store/promo-marquee-1400x560.png`
- **Screenshots (`1280x800`):**
  1. `extensions/chromium/store/screenshot-1-dark-1280x800.png`
  2. `extensions/chromium/store/screenshot-2-light-1280x800.png`
  3. `extensions/chromium/store/screenshot-3-modal-1280x800.png`

## Registered Chrome Web Store Draft ID

- **Extension ID:** `gelojoplgdnholgoehmidliobjbpfakp`
- Already wired into `ChromiumManifestInstaller.BuiltInOfficialOrigins` (`src/WirePull.Bridge/Browser/ChromiumManifestInstaller.cs`) and `extensions/chromium/popup.js`.
- Re-run `./extensions/chromium/pack.sh` before final submission so the updated `popup.js` is included in `artifacts/wirepull-chromium-extension.zip`.
