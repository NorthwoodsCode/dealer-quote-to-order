import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { Provider } from 'react-redux'
import { RouterProvider } from 'react-router/dom'
import './index.css'
import { router } from './app/router'
import { store } from './app/store'
import { startThemeSync } from './app/theme'
import { isPreview } from './backend'
import { registerServiceWorker } from './preview/registerServiceWorker'

startThemeSync()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>
  </StrictMode>,
)

registerServiceWorker(isPreview, import.meta.env.PROD, import.meta.env.BASE_URL)
