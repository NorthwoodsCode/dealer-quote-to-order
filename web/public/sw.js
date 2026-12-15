// Offline service worker for the preview build. `scripts/write-sw.mjs` fills in VERSION and
// PRECACHE after `vite build`; until then the lists are empty and the worker only caches on use.
const VERSION = 'dev'
const PRECACHE = []

const CACHE_PREFIX = 'ndsp-preview-'
const CACHE = CACHE_PREFIX + VERSION
const SCOPE = self.registration.scope
const INDEX = new URL('index.html', SCOPE).href
// Dev servers answer with `Vary: Origin`, and a module-script request carries an Origin header
// that the precache requests did not, so a header-aware match misses offline. Same-origin static
// files never differ by request header here, so matching ignores Vary.
const MATCH = { ignoreVary: true }

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(CACHE)
      // `reload` skips the HTTP cache, so the bytes stored under this version are this build's and
      // not a copy the browser kept from the previous deploy.
      .then((cache) => cache.addAll(PRECACHE.map((url) => new Request(url, { cache: 'reload' }))))
      .then(() => self.skipWaiting()),
  )
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((names) =>
        Promise.all(
          names
            .filter((name) => name.startsWith(CACHE_PREFIX) && name !== CACHE)
            .map((name) => caches.delete(name)),
        ),
      )
      .then(() => self.clients.claim()),
  )
})

async function answer(request) {
  const cache = await caches.open(CACHE)
  const cached = await cache.match(request, MATCH)
  if (cached) return cached
  let response
  try {
    response = await fetch(request)
  } catch (error) {
    if (request.mode === 'navigate') {
      const shell = await cache.match(INDEX, MATCH)
      if (shell) return shell
    }
    throw error
  }
  // Anything not precached (the _framework runtime, for one) is kept after its first use. A put
  // that fails (storage quota, a partial response) must not turn a good answer into an error.
  if (response.ok && response.status === 200) {
    try {
      await cache.put(request, response.clone())
    } catch {
      // The response is still returned below.
    }
  }
  return response
}

self.addEventListener('fetch', (event) => {
  const { request } = event
  if (request.method !== 'GET') return
  if (new URL(request.url).origin !== self.location.origin) return
  if (request.url === SCOPE + 'analytics.js' || request.url.startsWith(SCOPE + 'umami/')) return
  event.respondWith(answer(request))
})
