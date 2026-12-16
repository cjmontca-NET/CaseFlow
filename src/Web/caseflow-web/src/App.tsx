import type { Session } from './auth';
import { ReviewInbox } from './ReviewInbox';
import { SubmitCase } from './SubmitCase';

/** Citizens submit requests; civil servants review them. What each sees follows their roles. */
export function App({ session }: { session: Session }) {
  return (
    <>
      <header>
        <h1>CaseFlow</h1>
        <nav>
          <span>{session.name}</span>
          <button onClick={session.signOut}>Sign out</button>
        </nav>
      </header>
      <main>
        {session.isCitizen && <SubmitCase />}
        {session.isCivilServant && <ReviewInbox />}
        {!session.isCitizen && !session.isCivilServant && <p role="alert">Your account has no role in CaseFlow.</p>}
      </main>
    </>
  );
}
