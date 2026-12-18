import {
  createBrowserRouter,
  createHashRouter,
  createMemoryRouter,
  type RouteObject,
} from 'react-router'
import { isPreview } from '../backend'
import { simulatedInPreview } from './demoClass'
import { Layout } from './Layout'
import { CatalogPage, demoClass as catalogClass } from '../pages/CatalogPage'
import { ProductPage, demoClass as productClass } from '../pages/ProductPage'
import { CartPage, demoClass as cartClass } from '../pages/CartPage'
import { OrderPage, demoClass as orderClass } from '../pages/OrderPage'
import { OrdersPage, demoClass as ordersClass } from '../pages/OrdersPage'
import { ConfiguratorPage, demoClass as configuratorClass } from '../pages/ConfiguratorPage'
import { demoClass as homeClass, HomePage } from '../pages/HomePage'
import { demoClass as notFoundClass, NotFoundPage } from '../pages/NotFoundPage'
import { EdiPlaygroundPage, demoClass as ediPlaygroundClass } from '../pages/EdiPlaygroundPage'
import { OpsEdiPage, demoClass as opsEdiClass } from '../pages/OpsEdiPage'
import { OpsEdiDocumentPage, demoClass as opsEdiDocumentClass } from '../pages/OpsEdiDocumentPage'
import { OpsPage, demoClass as opsClass } from '../pages/OpsPage'
import { demoClass as signInClass, SignInPage } from '../pages/SignInPage'
import { demoClass as whatIsRealClass, WhatIsRealPage } from '../pages/WhatIsRealPage'
import { demoClass as quoteOutcomesClass, QuoteOutcomesPage } from '../pages/QuoteOutcomesPage'

export const routes: RouteObject[] = [
  {
    element: <Layout />,
    children: [
      {
        path: '/',
        element: <HomePage />,
        handle: { demoClass: simulatedInPreview(homeClass, isPreview) },
      },
      { path: '/products', element: <CatalogPage />, handle: { demoClass: catalogClass } },
      { path: '/products/:id', element: <ProductPage />, handle: { demoClass: productClass } },
      {
        path: '/configure/:model',
        element: <ConfiguratorPage />,
        handle: { demoClass: configuratorClass },
      },
      {
        path: '/cart',
        element: <CartPage />,
        handle: { demoClass: simulatedInPreview(cartClass, isPreview) },
      },
      {
        path: '/orders',
        element: <OrdersPage />,
        handle: { demoClass: simulatedInPreview(ordersClass, isPreview) },
      },
      {
        path: '/orders/:webOrderNumber',
        element: <OrderPage />,
        handle: { demoClass: simulatedInPreview(orderClass, isPreview) },
      },
      {
        path: '/ops',
        element: <OpsPage />,
        handle: { demoClass: simulatedInPreview(opsClass, isPreview) },
      },
      {
        path: '/edi/playground',
        element: <EdiPlaygroundPage />,
        handle: { demoClass: ediPlaygroundClass },
      },
      {
        path: '/ops/edi',
        element: <OpsEdiPage />,
        handle: { demoClass: simulatedInPreview(opsEdiClass, isPreview) },
      },
      {
        path: '/ops/edi/:id',
        element: <OpsEdiDocumentPage />,
        handle: { demoClass: simulatedInPreview(opsEdiDocumentClass, isPreview) },
      },
      {
        path: '/sign-in',
        element: <SignInPage />,
        handle: { demoClass: simulatedInPreview(signInClass, isPreview) },
      },
      {
        path: '/what-is-real',
        element: <WhatIsRealPage />,
        handle: { demoClass: whatIsRealClass },
      },
      {
        path: '/insights/quote-outcomes',
        element: <QuoteOutcomesPage />,
        handle: { demoClass: quoteOutcomesClass },
      },
      { path: '*', element: <NotFoundPage />, handle: { demoClass: notFoundClass } },
    ],
  },
]

/**
 * Preview builds use a hash router, so a refresh on Pages needs no server rule; full mode keeps
 * the browser router.
 */
export function createAppRouter(preview: boolean = isPreview) {
  return preview ? createHashRouter(routes) : createBrowserRouter(routes)
}

export const router = createAppRouter()

export function makeMemoryRouter(initialEntries: string[]) {
  return createMemoryRouter(routes, { initialEntries })
}
