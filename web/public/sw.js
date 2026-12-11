// Offline service worker for the preview build. `scripts/write-sw.mjs` fills in VERSION and
// PRECACHE after `vite build`; until then the lists are empty and the worker only caches on use.
const VERSION = 'dev'
const PRECACHE = []

const CACHE_PREFIX = 'ndsp-preview-'
const CACHE = CACHE_PREFIX + VERSION
const SCOPE = self.registration.scope
const INDEX = new URL('index.html', SCOPE).href

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(CACHE)
      .then((cache) => cache.addAll(PRECACHE))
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
  const cached = await cache.match(request)
  if (cached) return cached
  try {
    const response = await fetch(request)
    // Anything not precached (the _framework runtime, for one) is kept after its first use.
    if (response.ok) await cache.put(request, response.clone())
    return response
  } catch (error) {
    if (request.mode === 'navigate') {
      const shell = await cache.match(INDEX)
      if (shell) return shell
    }
    throw error
  }
}

self.addEventListener('fetch', (event) => {
  const { request } = event
  if (request.method !== 'GET') return
  if (new URL(request.url).origin !== self.location.origin) return
  event.respondWith(answer(request))
})
