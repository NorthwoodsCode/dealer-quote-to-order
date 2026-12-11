import { createBrowserRouter, createMemoryRouter, type RouteObject } from 'react-router'
import { Layout } from './Layout'
import { CatalogPage, demoClass as catalogClass } from '../pages/CatalogPage'
import { ProductPage, demoClass as productClass } from '../pages/ProductPage'
import { CartPage, demoClass as cartClass } from '../pages/CartPage'
import { OrderPage, demoClass as orderClass } from '../pages/OrderPage'
import { OrdersPage, demoClass as ordersClass } from '../pages/OrdersPage'
import { ConfiguratorPage, demoClass as configuratorClass } from '../pages/ConfiguratorPage'
import { demoClass as homeClass, HomePage } from '../pages/HomePage'
import { demoClass as notFoundClass, NotFoundPage } from '../pages/NotFoundPage'
import { demoClass as signInClass, SignInPage } from '../pages/SignInPage'

export const routes: RouteObject[] = [
  {
    element: <Layout />,
    children: [
      { path: '/', element: <HomePage />, handle: { demoClass: homeClass } },
      { path: '/products', element: <CatalogPage />, handle: { demoClass: catalogClass } },
      { path: '/products/:id', element: <ProductPage />, handle: { demoClass: productClass } },
      {
        path: '/configure/:model',
        element: <ConfiguratorPage />,
        handle: { demoClass: configuratorClass },
      },
      { path: '/cart', element: <CartPage />, handle: { demoClass: cartClass } },
      { path: '/orders', element: <OrdersPage />, handle: { demoClass: ordersClass } },
      {
        path: '/orders/:webOrderNumber',
        element: <OrderPage />,
        handle: { demoClass: orderClass },
      },
      { path: '/sign-in', element: <SignInPage />, handle: { demoClass: signInClass } },
      { path: '*', element: <NotFoundPage />, handle: { demoClass: notFoundClass } },
    ],
  },
]

export const router = createBrowserRouter(routes)

export function makeMemoryRouter(initialEntries: string[]) {
  return createMemoryRouter(routes, { initialEntries })
}
