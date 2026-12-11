import { configureStore } from '@reduxjs/toolkit'
import { storefrontApi } from '../api/storefrontApi'

export function makeStore() {
  return configureStore({
    reducer: { [storefrontApi.reducerPath]: storefrontApi.reducer },
    middleware: (getDefault) => getDefault().concat(storefrontApi.middleware),
  })
}

export const store = makeStore()

export type AppStore = ReturnType<typeof makeStore>
export type RootState = ReturnType<AppStore['getState']>
export type AppDispatch = AppStore['dispatch']
