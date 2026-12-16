import { configureStore } from '@reduxjs/toolkit';
import { api, type ApiContext } from './api';

export const createStore = (getAccessToken: ApiContext['getAccessToken']) =>
  configureStore({
    reducer: { [api.reducerPath]: api.reducer },
    middleware: (getDefault) =>
      getDefault({ thunk: { extraArgument: { getAccessToken } satisfies ApiContext } }).concat(api.middleware),
  });
