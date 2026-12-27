// What .NET cannot reach by itself in a browser. Program.cs and its neighbours call these.

let database;
let keyOfThisBrowser;

function open() {
  return database ??= new Promise((resolve, reject) => {
    const asked = indexedDB.open('smtx', 1);
    asked.onupgradeneeded = () => ['files', 'sign-ins', 'keys'].forEach(name => asked.result.createObjectStore(name));
    asked.onsuccess = () => resolve(asked.result);
    asked.onerror = () => reject(asked.error);
  });
}

async function run(store, mode, work) {
  const change = (await open()).transaction(store, mode);
  const asked = work(change.objectStore(store));
  return await new Promise((resolve, reject) => {
    change.oncomplete = () => resolve(asked.result);
    change.onabort = change.onerror = () => reject(change.error ?? asked.error);
  });
}

/** True in the only tab with the app. The others would write over its settings. Lasts until the tab is closed. */
export function beTheOnlyOne() {
  if (!navigator.locks) return Promise.resolve(true);
  return new Promise(resolve => {
    navigator.locks.request('smtx', { ifAvailable: true }, lock => {
      resolve(lock !== null);
      return lock === null ? undefined : new Promise(() => { });
    }).catch(() => resolve(true));
  });
}

/** All files as JSON: their texts by name. */
export async function loadFiles() {
  const names = await run('files', 'readonly', files => files.getAllKeys());
  const texts = await run('files', 'readonly', files => files.getAll());
  return JSON.stringify(Object.fromEntries(names.map((name, i) => [name, texts[i]])));
}

export async function saveFile(name, text) {
  await run('files', 'readwrite', files => files.put(text, name));
}

export async function deleteFile(name) {
  await run('files', 'readwrite', files => files.delete(name));
}

export function canKeepSecrets() {
  return globalThis.crypto?.subtle !== undefined && globalThis.indexedDB !== undefined;
}

/** The browser never gives this key away, not even to this page, which can only use it. */
async function key() {
  if (!keyOfThisBrowser) {
    keyOfThisBrowser = await run('keys', 'readonly', keys => keys.get('sign-ins'));
    if (!keyOfThisBrowser) {
      const made = await crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
      await run('keys', 'readwrite', keys => keys.put(made, 'sign-ins'));
      keyOfThisBrowser = made;
    }
  }
  return keyOfThisBrowser;
}

export async function saveSecret(name, text) {
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const locked = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, await key(), new TextEncoder().encode(text));
  await run('sign-ins', 'readwrite', secrets => secrets.put({ iv, locked }, name));
}

export async function loadSecret(name) {
  const kept = await run('sign-ins', 'readonly', secrets => secrets.get(name));
  return kept ? new TextDecoder().decode(await crypto.subtle.decrypt({ name: 'AES-GCM', iv: kept.iv }, await key(), kept.locked)) : null;
}

export async function deleteSecret(name) {
  await run('sign-ins', 'readwrite', secrets => secrets.delete(name));
}

/** The page that EVE's sign-in page comes back to. It lies beside this one. */
export function callbackAddress() {
  return new URL('callback.html', document.baseURI).href;
}

/** Calls back with the whole address when EVE's page has come back, in its own tab. */
export function listenForSignIn(arrived) {
  const channel = new BroadcastChannel('smtx-sign-in');
  channel.onmessage = message => {
    if (typeof message.data?.address === 'string') {
      channel.postMessage({ text: arrived(message.data.address) });
    }
  };
}

export function reload() {
  location.reload();
}

let sound;

export function play(wav) {
  sound?.pause();
  if (sound) URL.revokeObjectURL(sound.src);
  sound = new Audio(URL.createObjectURL(new Blob([wav], { type: 'audio/wav' })));
  sound.play().catch(error => console.warn(`Cannot play a sound: ${error.message}`)); // before the first click in the page, browsers do not allow it
}

export function speak(text, volume, language) {
  const voices = globalThis.speechSynthesis?.getVoices() ?? [];
  const short = language.split('-')[0].toLowerCase();
  const voice = voices.find(voice => voice.lang.toLowerCase().split(/[-_]/)[0] === short);
  if (!voice) return false;
  const speech = new SpeechSynthesisUtterance(text);
  speech.voice = voice;
  speech.lang = voice.lang;
  speech.volume = volume;
  speechSynthesis.cancel();
  speechSynthesis.speak(speech);
  return true;
}

/**
 * Avalonia understands keys and compositions, but drops text that comes in one piece, such as a word that a phone suggests or an emoji. This hands it over as a composition.
 * Keys never come here, because Avalonia stops them before.
 */
document.addEventListener('beforeinput', event => {
  if (event.inputType !== 'insertText' || event.isComposing || !event.data) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  const send = (name, data) => event.target.dispatchEvent(new CompositionEvent(name, { data, bubbles: true, cancelable: true }));
  send('compositionstart', '');
  send('compositionupdate', event.data);
  send('compositionend', event.data);
}, true);
