# WirePull Privacy Policy

Effective date: December 27, 2026

WirePull (including the WirePull desktop application and the WirePull Download Manager browser extension, published by LiteNova Solutions) operates exclusively on your local machine.

## Data Handled by the Browser Extension

When you explicitly trigger an action in the browser extension (right-clicking a link, media item, or highlighted text and choosing "Download with WirePull", or pasting URLs into the extension popup and clicking "Download with WirePull"), the extension reads only the data required to hand that transfer to your local WirePull desktop application over Chromium Native Messaging (`solutions.litenova.wirepull`):

- The target HTTP/HTTPS URL(s) you selected or pasted.
- The originating page `Referer` header, if present.
- Cookies for the target URL(s) via `chrome.cookies.getAll`, so authenticated downloads work in the local desktop client.
- Your browser `User-Agent` string.

## Data Collection and Transmission

- WirePull does **not** collect, store, sell, or transmit any browsing history, URLs, cookies, analytics, crash reports, or personal data to LiteNova Solutions or any third party.
- All extension-to-app communication stays strictly on your local computer through Chromium's standard stdio Native Messaging bridge and your local user Unix domain socket (`$XDG_RUNTIME_DIR/wirepull.sock`).
- The extension performs no background tracking, injects no content scripts into web pages, and loads no remote code.

## Local Storage

Downloaded files, transfer history (`catalog.json`), and user settings (`settings.json`) are stored locally under your XDG user directories (`$XDG_DATA_HOME/wirepull` and `$XDG_CONFIG_HOME/wirepull`) and remain completely under your control.

## Contact

Questions regarding this policy can be submitted at [github.com/Litenova-Solutions/WirePull/issues](https://github.com/Litenova-Solutions/WirePull/issues) or by email to `info@litenova.solutions`.
