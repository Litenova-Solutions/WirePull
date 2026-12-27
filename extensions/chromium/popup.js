const statusEl = document.getElementById("status");
const urlsEl = document.getElementById("urls");
const sendBtn = document.getElementById("send");
const hintEl = document.getElementById("hint");
const copyBtn = document.getElementById("copyCmd");

const OFFICIAL_CWS_ID = "gelojoplgdnholgoehmidliobjbpfakp";
const extensionId = chrome.runtime.id;
const installCmd = extensionId === OFFICIAL_CWS_ID
  ? "wirepull --install-browser-host"
  : `wirepull --install-browser-host ${extensionId}`;

function showUnlinkedHint(message) {
  hintEl.textContent = message || `Run once: ${installCmd}`;
  copyBtn.classList.add("visible");
}

chrome.runtime.sendMessage({ type: "ping" }, (res) => {
  if (res && res.ok) {
    statusEl.textContent = "Connected";
    statusEl.className = "status ok";
    hintEl.textContent = "Ready to send links to local WirePull app.";
    copyBtn.classList.remove("visible");
  } else {
    statusEl.textContent = "Host not linked";
    statusEl.className = "status err";
    showUnlinkedHint();
  }
});

copyBtn.addEventListener("click", async () => {
  try {
    await navigator.clipboard.writeText(installCmd);
    copyBtn.textContent = "Copied";
    setTimeout(() => {
      copyBtn.textContent = "Copy Cmd";
    }, 1500);
  } catch {
    hintEl.textContent = installCmd;
  }
});

sendBtn.addEventListener("click", () => {
  const text = urlsEl.value.trim();
  if (!text) {
    return;
  }

  sendBtn.disabled = true;
  chrome.runtime.sendMessage({ type: "addUrls", text }, (res) => {
    sendBtn.disabled = false;
    if (res && res.ok) {
      urlsEl.value = "";
      statusEl.textContent = `Added ${res.response?.addedCount ?? 1}`;
      statusEl.className = "status ok";
      copyBtn.classList.remove("visible");
    } else {
      statusEl.textContent = "Failed";
      statusEl.className = "status err";
      showUnlinkedHint(res?.error);
    }
  });
});
