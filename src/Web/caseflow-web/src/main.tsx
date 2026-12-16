import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { Provider } from 'react-redux';
import { App } from './App';
import { getAccessToken, signIn } from './auth';
import { createStore } from './store';
import './styles.css';

const root = createRoot(document.getElementById('root')!);

// Signing in happens once, before the app renders (StrictMode would otherwise run the callback twice).
signIn().then(
  (session) => {
    if (session) {
      root.render(
        <StrictMode>
          <Provider store={createStore(getAccessToken)}>
            <App session={session} />
          </Provider>
        </StrictMode>,
      );
    }
  },
  () => root.render(<p role="alert">Sign-in failed. Check that the identity provider is running and reload.</p>),
);
