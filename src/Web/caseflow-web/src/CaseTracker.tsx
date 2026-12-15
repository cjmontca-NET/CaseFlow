import { useState } from 'react';
import { useGetCaseQuery } from './api';
import { statusLabels } from './types';

/** Follows a submitted case. Triage is asynchronous, so it polls until the case has been triaged. */
export function CaseTracker({ id }: { id: string }) {
  const [settled, setSettled] = useState<string>();
  const { data } = useGetCaseQuery(id, { pollingInterval: settled === id ? 0 : 3000 });

  if (!data) return null;
  if (data.status === 'Triaged' || data.status === 'Closed') {
    if (settled !== id) setSettled(id);
  }

  return (
    <section className="card" aria-live="polite">
      <h2>{data.reference}</h2>
      <p className={`status ${data.status}`}>{statusLabels[data.status]}</p>
      {data.status === 'Submitted' && <p>The AI agent is reading your request. This can take a minute or two.</p>}
      <ol>
        {data.history.map((change) => (
          <li key={change.at}>
            {new Date(change.at).toLocaleString()} — {statusLabels[change.status]}
          </li>
        ))}
      </ol>
    </section>
  );
}
