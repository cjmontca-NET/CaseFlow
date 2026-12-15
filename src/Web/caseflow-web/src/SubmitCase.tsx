import { useState, type FormEvent } from 'react';
import { problemMessage, useSubmitCaseMutation } from './api';
import { CaseTracker } from './CaseTracker';
import type { NewCase } from './types';

export function SubmitCase() {
  const [submit, { isLoading, error }] = useSubmitCaseMutation();
  const [submittedId, setSubmittedId] = useState<string>();

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const result = await submit(Object.fromEntries(new FormData(form)) as unknown as NewCase);
    if (result.data) {
      setSubmittedId(result.data.id);
      form.reset();
    }
  }

  return (
    <>
      <form className="card" onSubmit={onSubmit}>
        <h2>Submit a request</h2>
        <label>
          Full name
          <input name="applicantName" required autoComplete="name" />
        </label>
        <label>
          Email
          <input name="applicantEmail" type="email" required autoComplete="email" />
        </label>
        <label>
          Subject
          <input name="subject" required />
        </label>
        <label>
          Description
          <textarea name="description" required minLength={20} rows={5} />
        </label>
        {error && <p role="alert">{problemMessage(error)}</p>}
        <button disabled={isLoading}>{isLoading ? 'Sending…' : 'Send request'}</button>
      </form>
      {submittedId && <CaseTracker id={submittedId} />}
    </>
  );
}
