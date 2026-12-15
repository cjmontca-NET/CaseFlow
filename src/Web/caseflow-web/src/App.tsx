import { useState } from 'react';
import { ReviewInbox } from './ReviewInbox';
import { SubmitCase } from './SubmitCase';

export function App() {
  const [view, setView] = useState<'citizen' | 'review'>('citizen');

  return (
    <>
      <header>
        <h1>CaseFlow</h1>
        <nav>
          <button aria-pressed={view === 'citizen'} onClick={() => setView('citizen')}>
            Citizen
          </button>
          <button aria-pressed={view === 'review'} onClick={() => setView('review')}>
            Review inbox
          </button>
        </nav>
      </header>
      <main>{view === 'citizen' ? <SubmitCase /> : <ReviewInbox />}</main>
    </>
  );
}
