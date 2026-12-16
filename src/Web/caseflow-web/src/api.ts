import { createApi, fetchBaseQuery } from '@reduxjs/toolkit/query/react';
import type { Case, CaseStatus, NewCase, Procedure, Review } from './types';

/** What the store hands to every request. */
export interface ApiContext {
  getAccessToken: () => Promise<string | undefined>;
}

export const api = createApi({
  reducerPath: 'api',
  baseQuery: fetchBaseQuery({
    baseUrl: `${window.location.origin}/api`,
    prepareHeaders: async (headers, { extra }) => {
      const token = await (extra as ApiContext).getAccessToken();
      if (token) headers.set('authorization', `Bearer ${token}`);
      return headers;
    },
  }),
  tagTypes: ['Case'],
  endpoints: (build) => ({
    getCase: build.query<Case, string>({
      query: (id) => `cases/${id}`,
      providesTags: (_result, _error, id) => [{ type: 'Case', id }],
    }),
    listCases: build.query<Case[], CaseStatus>({
      query: (status) => `cases?status=${status}`,
      providesTags: ['Case'],
    }),
    listProcedures: build.query<Procedure[], void>({
      query: () => 'procedures',
    }),
    submitCase: build.mutation<Case, NewCase>({
      query: (body) => ({ url: 'cases', method: 'POST', body }),
      invalidatesTags: ['Case'],
    }),
    reviewCase: build.mutation<Case, Review>({
      query: ({ id, ...body }) => ({ url: `cases/${id}/review`, method: 'POST', body }),
      invalidatesTags: ['Case'],
    }),
  }),
});

export const {
  useGetCaseQuery,
  useListCasesQuery,
  useListProceduresQuery,
  useSubmitCaseMutation,
  useReviewCaseMutation,
} = api;

/** The message of a ProblemDetails response, such as a broken domain rule. */
export function problemMessage(error: unknown): string {
  const data = (error as { data?: { detail?: string; title?: string } } | undefined)?.data;
  return data?.detail ?? data?.title ?? 'The service could not be reached. Try again.';
}
