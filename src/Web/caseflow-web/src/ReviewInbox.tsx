import { useState } from 'react';
import { useListCasesQuery, useListProceduresQuery } from './api';
import { ReviewForm } from './ReviewForm';

/** The cases the agent did not accept on its own (human-in-the-loop). */
export function ReviewInbox() {
  const { data: cases, isError } = useListCasesQuery('PendingHumanReview', { pollingInterval: 5000 });
  const { data: procedures } = useListProceduresQuery();
  const [selectedId, setSelectedId] = useState<string>();
  const selected = cases?.find((c) => c.id === selectedId);

  if (isError) return <p role="alert">The review inbox could not be loaded.</p>;
  if (!cases || !procedures) return <p>Loading…</p>;
  if (cases.length === 0) return <p>No cases are waiting for review.</p>;

  return (
    <div className="inbox">
      <ul aria-label="Cases to review">
        {cases.map((c) => (
          <li key={c.id}>
            <button aria-pressed={c.id === selectedId} onClick={() => setSelectedId(c.id)}>
              <strong>{c.reference}</strong> {c.subject}
              <span>{c.triage?.priority}</span>
            </button>
          </li>
        ))}
      </ul>
      {selected && <ReviewForm key={selected.id} item={selected} procedures={procedures} />}
    </div>
  );
}
