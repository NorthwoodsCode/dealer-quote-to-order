import { createBrowserRouter, createMemoryRouter, type RouteObject } from 'react-router'
import { Layout } from './Layout'
import { demoClass as homeClass, HomePage } from '../pages/HomePage'
import { demoClass as notFoundClass, NotFoundPage } from '../pages/NotFoundPage'
import { demoClass as signInClass, SignInPage } from '../pages/SignInPage'

export const routes: RouteObject[] = [
  {
    element: <Layout />,
    children: [
      { path: '/', element: <HomePage />, handle: { demoClass: homeClass } },
      { path: '/sign-in', element: <SignInPage />, handle: { demoClass: signInClass } },
      { path: '*', element: <NotFoundPage />, handle: { demoClass: notFoundClass } },
    ],
  },
]

export const router = createBrowserRouter(routes)

export function makeMemoryRouter(initialEntries: string[]) {
  return createMemoryRouter(routes, { initialEntries })
}
