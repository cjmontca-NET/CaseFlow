import { useState, type FormEvent } from 'react';
import { problemMessage, useReviewCaseMutation } from './api';
import { priorities, type Case, type Priority, type Procedure } from './types';

export function ReviewForm({ item, procedures }: { item: Case; procedures: Procedure[] }) {
  const [review, { isLoading, error }] = useReviewCaseMutation();
  const triage = item.triage;
  // An unknown code (UNCLASSIFIED) leaves the field empty, so the civil servant has to choose.
  const [procedureCode, setProcedureCode] = useState(
    procedures.some((p) => p.code === triage?.procedureCode) ? triage!.procedureCode : '',
  );
  const [priority, setPriority] = useState<Priority>(triage?.priority ?? 'Normal');
  const [summary, setSummary] = useState(triage?.summary ?? '');
  const [reviewer, setReviewer] = useState('');

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    void review({ id: item.id, procedureCode, priority, summary, reviewer });
  }

  return (
    <form className="card" onSubmit={onSubmit}>
      <h2>{item.reference}</h2>
      <p>
        <strong>{item.subject}</strong> — {item.applicantName} ({item.applicantEmail})
      </p>
      {/* The citizen's text is untrusted: React renders it as plain text. */}
      <blockquote>{item.description}</blockquote>
      {triage && (
        <>
          <p>Agent confidence: {Math.round(triage.confidence * 100)}%</p>
          {triage.missingInformation.length > 0 && (
            <>
              <p>Missing information:</p>
              <ul>
                {triage.missingInformation.map((missing) => (
                  <li key={missing}>{missing}</li>
                ))}
              </ul>
            </>
          )}
        </>
      )}
      <label>
        Procedure
        <select value={procedureCode} onChange={(e) => setProcedureCode(e.target.value)} required>
          <option value="">Choose a procedure</option>
          {procedures.map((p) => (
            <option key={p.code} value={p.code}>
              {p.name}
            </option>
          ))}
        </select>
      </label>
      <label>
        Priority
        <select value={priority} onChange={(e) => setPriority(e.target.value as Priority)}>
          {priorities.map((p) => (
            <option key={p}>{p}</option>
          ))}
        </select>
      </label>
      <label>
        Summary
        <textarea value={summary} onChange={(e) => setSummary(e.target.value)} rows={3} required />
      </label>
      <label>
        Reviewer
        <input value={reviewer} onChange={(e) => setReviewer(e.target.value)} required />
      </label>
      {error && <p role="alert">{problemMessage(error)}</p>}
      <button disabled={isLoading}>{isLoading ? 'Saving…' : 'Confirm triage'}</button>
    </form>
  );
}
