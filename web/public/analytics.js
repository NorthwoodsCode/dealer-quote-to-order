// Optional GitHub Pages analytics. Never forward document titles, URLs or application data.
;(() => {
  'use strict'
  const website = 'f7c81587-9633-408d-a0c0-af7abefc1767'
  const hostname = 'northwoodscode.github.io'
  const base = '/dealer-quote-to-order/'
  const tag = 'quote-to-order'
  if (!website || location.origin !== 'https://' + hostname || !location.pathname.startsWith(base))
    return
  if (navigator.webdriver || navigator.globalPrivacyControl || navigator.doNotTrack === '1') return
  if (window.umami || document.getElementById('northwoods-umami')) return
  if (location.pathname !== base && location.pathname !== base + 'index.html') return
  const url = base
  const title = 'Dealer Quote to Order'
  function enabled() {
    try {
      return navigator.onLine && !localStorage.getItem('umami.disabled')
    } catch {
      return false
    }
  }
  if (!enabled()) return

  // Use explicit events, independent of router activity, page text and form contents.
  const script = document.createElement('script')
  script.id = 'northwoods-umami'
  script.src = base + 'umami/script.js'
  script.async = true
  script.dataset.websiteId = website
  script.dataset.autoTrack = 'false'
  script.dataset.excludeSearch = 'true'
  script.dataset.excludeHash = 'true'
  script.dataset.tag = tag
  script.onload = () => {
    if (!window.umami) return
    function send(name) {
      if (!enabled()) return
      const fields = {
        website,
        hostname,
        url,
        title,
        tag,
        language: navigator.language,
        screen: screen.width + 'x' + screen.height,
      }
      if (name) fields.name = name
      // A blocked collector or storage failure must never affect the user action.
      Promise.resolve()
        .then(() => window.umami.track(fields))
        .catch(() => {})
    }
    send()
    window.addEventListener('northwoods:preview-order-submitted', () =>
      send('preview-order-submitted'),
    )
  }
  document.head.append(script)
})()
