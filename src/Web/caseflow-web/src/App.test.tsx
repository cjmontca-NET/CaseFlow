import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { Provider } from 'react-redux';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';
import type { Session } from './auth';
import { createStore } from './store';
import type { Case, Procedure } from './types';

const pending: Case = {
  id: '1',
  reference: 'EXP-2026-AAAA0001',
  applicantName: 'Test Citizen',
  applicantEmail: 'citizen@example.com',
  subject: 'Broken street light',
  description: '<b>The light</b> outside my house does not work.',
  submittedAt: '2026-01-01T10:00:00Z',
  status: 'PendingHumanReview',
  triage: {
    procedureCode: 'UNCLASSIFIED',
    priority: 'Normal',
    summary: 'The citizen reports a broken street light.',
    confidence: 0,
    missingInformation: ['procedure could not be determined'],
  },
  triagedByHuman: false,
  history: [{ status: 'Submitted', at: '2026-01-01T10:00:00Z', reason: 'Submitted by applicant' }],
};

const procedures: Procedure[] = [
  { code: 'QUEJA-SERVICIO', name: 'Service complaint', department: 'Services', requiredInformation: [], legalDeadlineDays: 30 },
];

const authorizations: (string | null)[] = [];

/** Answers each API call from a table of "METHOD /path" entries and records what was sent. */
function fakeApi(routes: Record<string, { status?: number; body: unknown }>) {
  const sent: unknown[] = [];
  authorizations.length = 0;
  vi.stubGlobal('fetch', async (request: Request) => {
    const { pathname } = new URL(request.url);
    authorizations.push(request.headers.get('authorization'));
    const route = routes[`${request.method} ${pathname}`];
    if (!route) return new Response(null, { status: 404 });
    if (request.method === 'POST') sent.push(await request.json());
    return Response.json(route.body, { status: route.status ?? 200 });
  });
  return sent;
}

const citizen: Session = { name: 'citizen', isCitizen: true, isCivilServant: false, signOut: () => {} };
const officer: Session = { ...citizen, name: 'officer', isCitizen: false, isCivilServant: true };

function renderApp(session: Session = citizen) {
  render(
    <Provider store={createStore(async () => `token-of-${session.name}`)}>
      <App session={session} />
    </Provider>,
  );
  return userEvent.setup();
}

async function fillRequest(user: ReturnType<typeof userEvent.setup>) {
  await user.type(screen.getByLabelText('Full name'), 'Test Citizen');
  await user.type(screen.getByLabelText('Email'), 'citizen@example.com');
  await user.type(screen.getByLabelText('Subject'), 'Broken street light');
  await user.type(screen.getByLabelText('Description'), 'The light outside my house does not work.');
  await user.click(screen.getByRole('button', { name: 'Send request' }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe('citizen view', () => {
  it('sends the request and follows the new case', async () => {
    const submitted: Case = { ...pending, status: 'Submitted', triage: null };
    const sent = fakeApi({
      'POST /api/cases': { status: 201, body: submitted },
      'GET /api/cases/1': { body: submitted },
    });
    const user = renderApp();

    await fillRequest(user);

    expect(await screen.findByRole('heading', { name: pending.reference })).toBeDefined();
    expect(sent).toEqual([
      {
        applicantName: 'Test Citizen',
        applicantEmail: 'citizen@example.com',
        subject: 'Broken street light',
        description: 'The light outside my house does not work.',
      },
    ]);
  });

  it('shows the reason when the service rejects the request', async () => {
    fakeApi({ 'POST /api/cases': { status: 422, body: { detail: 'Subject is required.' } } });
    const user = renderApp();

    await fillRequest(user);

    expect((await screen.findByRole('alert')).textContent).toBe('Subject is required.');
  });
});

describe('review inbox', () => {
  it('makes the civil servant choose a procedure and sends the review', async () => {
    const sent = fakeApi({
      'GET /api/cases': { body: [pending] },
      'GET /api/procedures': { body: procedures },
      'POST /api/cases/1/review': { body: { ...pending, status: 'Triaged' } },
    });
    const user = renderApp(officer);

    await user.click(await screen.findByRole('button', { name: /EXP-2026-AAAA0001/ }));

    const procedure = screen.getByLabelText<HTMLSelectElement>('Procedure');
    expect(procedure.value).toBe('');
    // The citizen's markup is shown as text, never rendered.
    expect(screen.getByText(pending.description)).toBeDefined();

    await user.selectOptions(procedure, 'QUEJA-SERVICIO');
    await user.click(screen.getByRole('button', { name: 'Confirm triage' }));

    await vi.waitFor(() =>
      expect(sent).toEqual([
        {
          procedureCode: 'QUEJA-SERVICIO',
          priority: 'Normal',
          summary: pending.triage!.summary,
        },
      ]),
    );
  });
});

describe('signed-in user', () => {
  it('sends their token with every call and shows only what their role allows', async () => {
    fakeApi({ 'GET /api/cases': { body: [] }, 'GET /api/procedures': { body: procedures } });
    renderApp(officer);

    expect(await screen.findByText('No cases are waiting for review.')).toBeDefined();
    expect(screen.queryByRole('button', { name: 'Send request' })).toBeNull();
    expect(authorizations).toEqual(['Bearer token-of-officer', 'Bearer token-of-officer']);
  });
});
