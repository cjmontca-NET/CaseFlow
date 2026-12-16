import { UserManager, type User } from 'oidc-client-ts';

/** Who is signed in, as the screens need it. */
export interface Session {
  name: string;
  isCitizen: boolean;
  isCivilServant: boolean;
  signOut: () => void;
}

// Aspire passes the identity provider's address; the fallback is the Keycloak it starts.
const users = new UserManager({
  authority: import.meta.env.VITE_AUTH_AUTHORITY ?? 'http://localhost:8088/realms/caseflow',
  client_id: 'caseflow-web',
  redirect_uri: `${window.location.origin}/`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  // Authorization code with PKCE: the browser holds no client secret.
  response_type: 'code',
  scope: 'openid profile',
});

export async function getAccessToken(): Promise<string | undefined> {
  const user = await users.getUser();
  return user && !user.expired ? user.access_token : undefined;
}

/**
 * Returns the session, or sends the browser to the identity provider and returns nothing.
 * Coming back from there, it finishes the sign-in first.
 */
export async function signIn(): Promise<Session | undefined> {
  const returning = new URLSearchParams(window.location.search).has('code');
  let user: User | null | undefined;
  if (returning) {
    user = await users.signinCallback();
    window.history.replaceState(null, '', window.location.pathname);
  } else {
    user = await users.getUser();
  }

  if (!user || user.expired) {
    await users.signinRedirect();
    return undefined;
  }

  // The roles only decide what to show. The APIs check them again on every call.
  const roles = (user.profile.roles as string[] | undefined) ?? [];
  return {
    name: user.profile.preferred_username ?? user.profile.sub,
    isCitizen: roles.includes('citizen'),
    isCivilServant: roles.includes('civil-servant'),
    signOut: () => void users.signoutRedirect(),
  };
}
