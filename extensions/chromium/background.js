const NATIVE_HOST = "solutions.litenova.wirepull";
const MENU_DOWNLOAD_SINGLE = "wirepull-download-link";
const MENU_DOWNLOAD_SELECTION = "wirepull-download-selection";

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.removeAll(() => {
    chrome.contextMenus.create({
      id: MENU_DOWNLOAD_SINGLE,
      title: "Download with WirePull",
      contexts: ["link", "image", "video", "audio"]
    });

    chrome.contextMenus.create({
      id: MENU_DOWNLOAD_SELECTION,
      title: "Download selected URLs with WirePull",
      contexts: ["selection"]
    });
  });
});

function extractHttpUrls(text) {
  if (!text) {
    return [];
  }

  const matches = text.match(/https?:\/\/[^\s"'<>()]+/gi) || [];
  const seen = new Set();
  const urls = [];
  for (const raw of matches) {
    const cleaned = raw.replace(/[.,;!?]+$/, "");
    if (!seen.has(cleaned)) {
      seen.add(cleaned);
      urls.push(cleaned);
    }
  }

  return urls;
}

async function readCookieHeader(url) {
  try {
    const cookies = await chrome.cookies.getAll({ url });
    if (!cookies || cookies.length === 0) {
      return null;
    }

    return cookies.map((c) => `${c.name}=${c.value}`).join("; ");
  } catch {
    return null;
  }
}

async function sendToWirePull(urls, referer, activateWindow) {
  const items = [];
  for (const url of urls) {
    const cookieHeader = await readCookieHeader(url);
    items.push({
      url,
      referer: referer || null,
      cookies: cookieHeader,
      userAgent: navigator.userAgent,
      promptUser: false
    });
  }

  return chrome.runtime.sendNativeMessage(NATIVE_HOST, {
    command: "add",
    activateWindow: Boolean(activateWindow),
    items
  });
}

function flashBadge(text, bgColor, fgColor) {
  if (!chrome.action || !chrome.action.setBadgeText) {
    return;
  }

  chrome.action.setBadgeBackgroundColor({ color: bgColor });
  if (chrome.action.setBadgeTextColor) {
    chrome.action.setBadgeTextColor({ color: fgColor });
  }

  chrome.action.setBadgeText({ text });
  setTimeout(() => {
    chrome.action.setBadgeText({ text: "" });
  }, 2200);
}

chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  const referer = info.pageUrl || (tab && tab.url) || null;
  let urls = [];

  if (info.menuItemId === MENU_DOWNLOAD_SINGLE) {
    const target = info.linkUrl || info.srcUrl;
    if (target && /^https?:\/\//i.test(target)) {
      urls = [target];
    }
  } else if (info.menuItemId === MENU_DOWNLOAD_SELECTION) {
    urls = extractHttpUrls(info.selectionText || "");
  }

  if (urls.length === 0) {
    return;
  }

  try {
    const res = await sendToWirePull(urls, referer, false);
    const added = (res && res.addedCount) || urls.length;
    flashBadge(`+${added}`, "#EFA73A", "#0F1B33");
  } catch (err) {
    console.error("WirePull native host error:", err);
    flashBadge("!", "#A81B38", "#FFFFFF");
  }
});

chrome.runtime.onMessage.addListener((message, _sender, sendResponse) => {
  if (!message) {
    return false;
  }

  if (message.type === "ping") {
    chrome.runtime
      .sendNativeMessage(NATIVE_HOST, { command: "ping", items: [] })
      .then((res) => sendResponse({ ok: Boolean(res && res.accepted), response: res }))
      .catch((err) => sendResponse({ ok: false, error: String(err) }));
    return true;
  }

  if (message.type === "addUrls") {
    const urls = extractHttpUrls(message.text || "");
    if (urls.length === 0) {
      sendResponse({ ok: false, error: "No HTTP or HTTPS URLs found." });
      return false;
    }

    sendToWirePull(urls, null, true)
      .then((res) => sendResponse({ ok: Boolean(res && res.accepted), response: res }))
      .catch((err) => sendResponse({ ok: false, error: String(err) }));
    return true;
  }

  return false;
});
