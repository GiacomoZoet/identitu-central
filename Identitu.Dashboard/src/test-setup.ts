// Node 25 exposes a built-in `localStorage` global that lacks `.clear()` and
// other Storage methods. jsdom also provides localStorage but populateGlobal
// skips it because `localStorage` is already present on globalThis.
// We force-replace the Node built-in with jsdom's fully-featured Storage.
// `window` is the jsdom global in this context (vitest jsdom environment sets window = global).

// Delete the Node native localStorage so jsdom's one can be used
// by overriding it with a proper in-memory Storage implementation.
const _storage: Record<string, string> = {}

const mockLocalStorage: Storage = {
  get length() {
    return Object.keys(_storage).length
  },
  clear() {
    Object.keys(_storage).forEach(k => delete _storage[k])
  },
  getItem(key: string) {
    return key in _storage ? _storage[key] : null
  },
  setItem(key: string, value: string) {
    _storage[key] = String(value)
  },
  removeItem(key: string) {
    delete _storage[key]
  },
  key(index: number) {
    return Object.keys(_storage)[index] ?? null
  },
}

Object.defineProperty(globalThis, 'localStorage', {
  value: mockLocalStorage,
  writable: true,
  configurable: true,
})
